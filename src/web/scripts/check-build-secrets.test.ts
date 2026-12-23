// @vitest-environment node
import { spawnSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it } from 'vitest';
import { findSecretReferences, scanDirectory } from './check-build-secrets.ts';

// Synthetic placeholders only, never real keys.
describe('findSecretReferences', () => {
  it.each([
    'const k = "LAMAPOLL_API_KEY"',
    'settings.LamaPoll__ApiKey',
    'headers["x-api-key"] = "[API_KEY]"',
    'fetch(url, { apiKey })',
    '@Microsoft.KeyVault(SecretUri=https://[VAULT].vault.azure.net/secrets/x)',
    'https://[VAULT].vault.azure.net/',
    'DefaultEndpointsProtocol=https;AccountKey=[KEY]',
    'client_secret=[SECRET]',
    'clientSecret:"[CLIENT_SECRET]"',
    'client-secret: [CLIENT_SECRET]',
    // Escaped JSON, e.g. a JSON string inlined into the bundle.
    '{\\"clientSecret\\":\\"abcdefghij1234\\"}',
    '-----BEGIN PRIVATE KEY-----',
  ])('finds a secret reference in %s', (content) => {
    expect(findSecretReferences(content)).not.toEqual([]);
  });

  it('finds a canary value, e.g. a secret inlined by Vite', () => {
    const canary = 'NFR32-CANARY-12345';

    expect(findSecretReferences(`const k="${canary}"`, [canary])).toEqual([
      { name: 'Canary value', match: canary },
    ]);
  });

  // MSAL ships the OAuth parameter names of confidential clients; they are names, not secrets.
  it.each([
    'at=`client_secret`,ot=`client_assertion`',
    'ef={clientSecret:``,clientAssertion:void 0}',
    'this.config.clientCredentials.clientSecret&&au(t)',
  ])("accepts MSAL's client secret parameter names in %s", (content) => {
    expect(findSecretReferences(content)).toEqual([]);
  });

  it('rejects canaries that are too short to be unique', () => {
    expect(() => findSecretReferences('x', ['abc'])).toThrow(/canary/i);
  });

  it('accepts harmless bundle content', () => {
    const content =
      'const t="Hallo Welt!";fetch("/api/hello");__CLIENT_INTERNALS_DO_NOT_USE_OR_WARN_USERS_THEY_CANNOT_UPGRADE';

    expect(findSecretReferences(content)).toEqual([]);
  });
});

describe('scanDirectory', () => {
  let dir: string;

  afterEach(() => {
    rmSync(dir, { recursive: true, force: true });
  });

  it('reports the file of each finding, also in subdirectories', () => {
    dir = mkdtempSync(join(tmpdir(), 'build-'));
    mkdirSync(join(dir, 'assets'));
    writeFileSync(join(dir, 'index.html'), '<p>Hallo</p>');
    writeFileSync(join(dir, 'assets', 'app.js'), 'x="AccountKey=[KEY]"');

    const findings = scanDirectory(dir);

    expect(findings).toHaveLength(1);
    expect(findings[0]?.file).toBe(join('assets', 'app.js'));
  });

  it('reports a canary value in the build output', () => {
    dir = mkdtempSync(join(tmpdir(), 'build-'));
    writeFileSync(join(dir, 'app.js'), 'const key="NFR32-CANARY-12345"');

    const findings = scanDirectory(dir, ['NFR32-CANARY-12345']);

    expect(findings).toEqual([
      { file: 'app.js', name: 'Canary value', match: 'NFR32-CANARY-12345' },
    ]);
  });

  it('fails if the directory has no files, so a missing build is not a pass', () => {
    dir = mkdtempSync(join(tmpdir(), 'build-'));

    expect(() => scanDirectory(dir)).toThrow(/no files/);
  });

  it('fails with a hint if the directory does not exist', () => {
    dir = join(mkdtempSync(join(tmpdir(), 'build-')), 'dist');

    expect(() => scanDirectory(dir)).toThrow(
      /dist does not exist. Run the build first/,
    );
  });
});

describe('check-build-secrets command', () => {
  const script = fileURLToPath(
    new URL('./check-build-secrets.ts', import.meta.url),
  );
  let dir: string;

  afterEach(() => {
    rmSync(dir, { recursive: true, force: true });
  });

  function run(env: Record<string, string>, content = '<p>Hallo</p>') {
    dir = mkdtempSync(join(tmpdir(), 'build-'));
    writeFileSync(join(dir, 'index.html'), content);
    const baseEnv = { ...process.env };
    delete baseEnv.CI;
    delete baseEnv.NFR32_CANARY;
    return spawnSync(process.execPath, [script, dir], {
      env: { ...baseEnv, ...env },
      encoding: 'utf8',
    });
  }

  it('passes locally without a canary', () => {
    expect(run({}).status).toBe(0);
  });

  it.each(['', '0', 'false', 'FALSE'])('treats CI=%j as not CI', (ci) => {
    expect(run({ CI: ci }).status).toBe(0);
  });

  it('fails in CI without a canary, so the canary check cannot be skipped by accident', () => {
    const result = run({ CI: 'true' });

    expect(result.status).toBe(1);
    expect(result.stderr).toMatch(/NFR32_CANARY/);
  });

  it('fails in CI with an empty canary', () => {
    expect(run({ CI: 'true', NFR32_CANARY: '' }).status).toBe(1);
  });

  it('names the file and the finding, but never prints the matched value (NFR-31/32)', () => {
    const value = 'SYNTHETIC-SECRET-VALUE-123';

    const result = run({}, `x={clientSecret:"${value}"}`);

    expect(result.status).toBe(1);
    expect(result.stderr).toContain('index.html: Client secret');
    expect(result.stderr + result.stdout).not.toContain(value);
  });

  it('passes in CI with a canary that is not in the build output', () => {
    expect(run({ CI: 'true', NFR32_CANARY: 'NFR32-CANARY-12345' }).status).toBe(
      0,
    );
  });
});
