// Local OpenID Connect issuer for development and tests only, never deployed.
// It stands in for Entra ID, so local runs, API tests (Bruno) and end-to-end tests (Playwright) need no
// tenant access. The API validates its tokens with the same code as Entra ID tokens; only the configuration
// differs (see src/SurveyReporter.Api/local.settings.sample.json and docs/decisions/0006-sign-in-and-testing.md).
//
// - Listens on 127.0.0.1 only. Its signing key is a throwaway key, generated on the first start and kept in the
//   system temp folder (outside the repository), so a running API keeps trusting it after a restart of the mock.
//   Delete the folder to get a new key.
// - The browser reaches it through the Vite server (same origin, HTTPS), because MSAL requires an HTTPS
//   authority. The API reads the metadata and keys directly over HTTP on the loopback address.
// - Everyone is signed in without a password. The persona (query parameter "persona" on /authorize or
//   /test-token) chooses the test case: "social-visionary" (default), "no-role" or "unassigned".
// - All names and IDs are synthetic.
import { createHash, createPrivateKey, createPublicKey, generateKeyPairSync, randomBytes, sign } from 'node:crypto';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const issuer = 'https://localhost/mock-issuer';
const audience = 'local-survey-reporter-api';
const clientId = 'local-survey-reporter-web';
const basePath = '/mock-issuer';
const tenantId = '00000000-0000-0000-0000-000000000000';
const tokenLifetimeSeconds = 3600;

const personas = {
  'social-visionary': { name: 'Test Social Visionary', roles: ['SocialVisionary'] },
  'no-role': { name: 'Test ohne Rolle', roles: [] },
  // Not assigned to the API: Entra ID refuses to issue a token (AADSTS50105).
  unassigned: null,
};

function loadOrCreateKey() {
  const dir = join(tmpdir(), 'survey-reporter-mock-issuer');
  const file = join(dir, 'signing-key.pem');
  try {
    return createPrivateKey(readFileSync(file));
  } catch {
    const { privateKey: key } = generateKeyPairSync('rsa', { modulusLength: 2048 });
    mkdirSync(dir, { recursive: true });
    writeFileSync(file, key.export({ type: 'pkcs8', format: 'pem' }), { mode: 0o600 });
    return key;
  }
}

const privateKey = loadOrCreateKey();
const publicKey = createPublicKey(privateKey);
const keyId = createHash('sha256').update(publicKey.export({ type: 'spki', format: 'der' })).digest('base64url').slice(0, 16);
const jwks = { keys: [{ ...publicKey.export({ format: 'jwk' }), kid: keyId, use: 'sig', alg: 'RS256' }] };

const codes = new Map();
const refreshTokens = new Map();

const base64url = (value) => Buffer.from(value).toString('base64url');

function signJwt(claims) {
  const header = base64url(JSON.stringify({ alg: 'RS256', typ: 'JWT', kid: keyId }));
  const payload = base64url(JSON.stringify(claims));
  const signature = sign('sha256', Buffer.from(`${header}.${payload}`), privateKey).toString('base64url');
  return `${header}.${payload}.${signature}`;
}

function subjectOf(persona) {
  return createHash('sha256').update(persona).digest('hex').slice(0, 32);
}

function accessToken({ persona, client, scope, aud = audience }) {
  const now = Math.floor(Date.now() / 1000);
  const { name, roles } = personas[persona];
  return signJwt({
    iss: issuer,
    aud,
    azp: client,
    sub: subjectOf(persona),
    oid: subjectOf(persona),
    tid: tenantId,
    name,
    roles,
    scp: scope,
    iat: now,
    nbf: now,
    exp: now + tokenLifetimeSeconds,
    ver: '2.0',
  });
}

function idToken({ persona, client, nonce }) {
  const now = Math.floor(Date.now() / 1000);
  return signJwt({
    iss: issuer,
    aud: client,
    sub: subjectOf(persona),
    oid: subjectOf(persona),
    tid: tenantId,
    name: personas[persona].name,
    preferred_username: `${persona}@example.invalid`,
    nonce,
    iat: now,
    nbf: now,
    exp: now + tokenLifetimeSeconds,
    ver: '2.0',
  });
}

function tokenResponse(grant) {
  const refreshToken = randomBytes(32).toString('base64url');
  refreshTokens.set(refreshToken, grant);
  return {
    token_type: 'Bearer',
    scope: grant.requestedScopes.join(' '),
    expires_in: tokenLifetimeSeconds,
    access_token: accessToken({ persona: grant.persona, client: grant.client, scope: 'access_as_user' }),
    id_token: idToken(grant),
    refresh_token: refreshToken,
    // Entra ID adds client_info (user and tenant ID); MSAL builds its account from it.
    client_info: base64url(JSON.stringify({ uid: subjectOf(grant.persona), utid: tenantId })),
  };
}

// Only the local frontend may receive codes and logout redirects: the Vite dev server (pnpm dev) and
// the preview server of the end-to-end tests. MSAL uses the origin followed by "/".
const allowedRedirectUris = ['https://localhost:5173/', 'https://localhost:4173/'];

/** The allowed redirect URI equal to the value, or undefined. Redirects use the allowlist entry, never the value. */
function allowedRedirect(value) {
  return allowedRedirectUris.find((uri) => uri === value);
}

/**
 * Every response with a body is JSON. Request values may appear in it (e.g. a requested scope), so browsers
 * must never treat it as HTML: fixed content type and no content sniffing.
 */
function send(response, status, body) {
  response.writeHead(status, {
    'Cache-Control': 'no-store',
    'Content-Type': 'application/json; charset=utf-8',
    'X-Content-Type-Options': 'nosniff',
  });
  response.end(JSON.stringify(body));
}

async function readForm(request) {
  let body = '';
  for await (const chunk of request) {
    body += chunk;
  }
  return new URLSearchParams(body);
}

/**
 * Endpoints are announced at the origin the caller used: the Vite server's HTTPS origin for the browser,
 * the loopback address for the API.
 */
function publicBase(request, ownHost) {
  const host = request.headers.host ?? ownHost;
  return host === ownHost ? `http://${host}${basePath}` : `https://${host}${basePath}`;
}

function createMockIssuer({ host = '127.0.0.1', port = 7072 } = {}) {
  const ownHost = `${host}:${port}`;
  return createServer(async (request, response) => {
    const url = new URL(request.url ?? '/', `http://${ownHost}`);
    const path = url.pathname.startsWith(basePath) ? url.pathname.slice(basePath.length) : null;
    const base = publicBase(request, ownHost);

    if (request.method === 'GET' && (path === '/.well-known/openid-configuration' || path === '/v2.0/.well-known/openid-configuration')) {
      return send(response, 200, {
        issuer,
        authorization_endpoint: `${base}/authorize`,
        token_endpoint: `${base}/token`,
        end_session_endpoint: `${base}/logout`,
        jwks_uri: `${base}/keys`,
        response_types_supported: ['code'],
        response_modes_supported: ['query', 'fragment'],
        subject_types_supported: ['pairwise'],
        id_token_signing_alg_values_supported: ['RS256'],
        scopes_supported: ['openid', 'profile', 'offline_access'],
        code_challenge_methods_supported: ['S256'],
      });
    }

    if (request.method === 'GET' && path === '/keys') {
      return send(response, 200, jwks);
    }

    if (request.method === 'GET' && path === '/authorize') {
      const redirectUri = allowedRedirect(url.searchParams.get('redirect_uri'));
      if (!redirectUri) {
        return send(response, 400, { error: 'invalid_request', error_description: 'redirect_uri is not a local frontend' });
      }
      const persona = url.searchParams.get('persona') ?? 'social-visionary';
      if (!Object.hasOwn(personas, persona)) {
        return send(response, 400, { error: 'invalid_request', error_description: 'unknown persona' });
      }
      const params = new URLSearchParams({ state: url.searchParams.get('state') ?? '' });
      if (personas[persona] === null) {
        params.set('error', 'access_denied');
        params.set('error_description', 'AADSTS50105: The signed in user is not assigned to a role for the application (mock).');
      } else {
        const code = randomBytes(32).toString('base64url');
        codes.set(code, {
          persona,
          client: url.searchParams.get('client_id') ?? '',
          nonce: url.searchParams.get('nonce') ?? undefined,
          challenge: url.searchParams.get('code_challenge') ?? '',
          redirectUri,
          requestedScopes: (url.searchParams.get('scope') ?? '').split(' ').filter(Boolean),
        });
        params.set('code', code);
      }
      const separator = url.searchParams.get('response_mode') === 'query' ? '?' : '#';
      response.writeHead(302, { Location: `${redirectUri}${separator}${params}`, 'Cache-Control': 'no-store' });
      return response.end();
    }

    if (request.method === 'POST' && path === '/token') {
      const form = await readForm(request);
      if (form.get('grant_type') === 'authorization_code') {
        const grant = codes.get(form.get('code') ?? '');
        codes.delete(form.get('code') ?? '');
        const verifier = form.get('code_verifier') ?? '';
        const challenge = createHash('sha256').update(verifier).digest('base64url');
        if (!grant || grant.challenge !== challenge || grant.client !== form.get('client_id')
          || grant.redirectUri !== form.get('redirect_uri')) {
          return send(response, 400, { error: 'invalid_grant' });
        }
        return send(response, 200, tokenResponse(grant));
      }
      if (form.get('grant_type') === 'refresh_token') {
        const grant = refreshTokens.get(form.get('refresh_token') ?? '');
        if (!grant || grant.client !== form.get('client_id')) {
          return send(response, 400, { error: 'invalid_grant' });
        }
        return send(response, 200, tokenResponse({ ...grant, nonce: undefined }));
      }
      return send(response, 400, { error: 'unsupported_grant_type' });
    }

    if (request.method === 'GET' && path === '/logout') {
      const requested = url.searchParams.get('post_logout_redirect_uri');
      if (requested === null) {
        return send(response, 200, { signedOut: true });
      }
      const target = allowedRedirect(requested);
      if (!target) {
        return send(response, 400, { error: 'invalid_request', error_description: 'post_logout_redirect_uri is not a local frontend' });
      }
      response.writeHead(302, { Location: target, 'Cache-Control': 'no-store' });
      return response.end();
    }

    // API tests (Bruno): a token without the browser flow. Parameters choose the test case.
    if (request.method === 'GET' && path === '/test-token') {
      const persona = url.searchParams.get('persona') ?? 'social-visionary';
      if (!Object.hasOwn(personas, persona) || !personas[persona]) {
        return send(response, 400, { error: 'unknown or unassigned persona' });
      }
      return send(response, 200, {
        access_token: accessToken({
          persona,
          client: url.searchParams.get('client_id') ?? clientId,
          scope: url.searchParams.get('scope') ?? 'access_as_user',
          aud: url.searchParams.get('audience') ?? audience,
        }),
      });
    }

    return send(response, 404, { error: 'not_found' });
  });
}

const port = Number(process.env.MOCK_ISSUER_PORT ?? 7072);
createMockIssuer({ port }).listen(port, '127.0.0.1', () => {
  console.log(`Mock issuer (local tests only) on http://127.0.0.1:${port}${basePath}`);
});
