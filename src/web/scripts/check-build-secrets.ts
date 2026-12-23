// NFR-32: the LamaPoll API key must never reach the client.
// Scans the frontend build output for references to the API key or other secrets.
//
// LamaPoll keys have no known pattern, so the scan can't recognize a real key.
// Instead, CI builds the frontend with a random canary value in every variable
// that could hold the key (NFR32_CANARY, see .github/workflows/ci.yml) and fails
// if the canary appears in the build output, e.g. because Vite inlined it.
// The main protection is still that the frontend never receives the key.
import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const minimumCanaryLength = 12;

const secretPatterns: { name: string; pattern: RegExp }[] = [
  { name: 'API key reference', pattern: /api[_-]?key/i },
  { name: 'LamaPoll key reference', pattern: /lama_*poll[\w.:-]*key/i },
  { name: 'Key Vault reference', pattern: /@Microsoft\.KeyVault/i },
  { name: 'Key Vault URL', pattern: /\.vault\.azure\.net/i },
  { name: 'Storage account key', pattern: /AccountKey=/i },
  // An assigned value, not just the name: MSAL ships the OAuth parameter names
  // client_secret and clientSecret of confidential clients. Quotes may be escaped
  // (JSON inside a string). Blind spots: a value assigned to a minified variable
  // without the name nearby, and URL- or otherwise encoded names. The canary check
  // and keeping secrets out of the frontend remain the main protection.
  {
    name: 'Client secret',
    pattern:
      /client[_-]?secret\\*["'`]?\s*[:=]\s*\\*["'`]?[^"'`\\\s,;&)}]{8,}/i,
  },
  { name: 'Private key', pattern: /-----BEGIN [A-Z ]*PRIVATE KEY-----/ },
];

export interface Finding {
  file: string;
  name: string;
  match: string;
}

export function findSecretReferences(
  content: string,
  canaries: readonly string[] = [],
): { name: string; match: string }[] {
  for (const canary of canaries) {
    if (canary.length < minimumCanaryLength) {
      throw new Error(
        `A canary must have at least ${minimumCanaryLength} characters.`,
      );
    }
  }

  const patternFindings = secretPatterns.flatMap(({ name, pattern }) => {
    const match = pattern.exec(content);
    return match ? [{ name, match: match[0] }] : [];
  });
  const canaryFindings = canaries
    .filter((canary) => content.includes(canary))
    .map((canary) => ({ name: 'Canary value', match: canary }));

  return [...patternFindings, ...canaryFindings];
}

export function scanDirectory(
  dir: string,
  canaries: readonly string[] = [],
): Finding[] {
  if (!existsSync(dir)) {
    throw new Error(`${dir} does not exist. Run the build first.`);
  }

  const files = readdirSync(dir, { recursive: true, withFileTypes: true })
    .filter((entry) => entry.isFile())
    .map((entry) => join(entry.parentPath, entry.name));

  if (files.length === 0) {
    throw new Error(`${dir} has no files. Run the build first.`);
  }

  return files.flatMap((path) =>
    findSecretReferences(readFileSync(path, 'utf8'), canaries).map(
      (finding) => ({
        file: relative(dir, path),
        ...finding,
      }),
    ),
  );
}

function main(dir: string, canary: string | undefined, isCI: boolean): void {
  if (isCI && !canary) {
    console.error(
      'NFR-32: NFR32_CANARY must be set in CI, so the canary check is not skipped.',
    );
    process.exit(1);
  }

  const findings = scanDirectory(dir, canary ? [canary] : []);
  // Only the file and the kind of finding: the matched text could be a real secret (NFR-31/32).
  for (const { file, name } of findings) {
    console.error(`${file}: ${name}`);
  }
  if (findings.length > 0) {
    console.error(
      `NFR-32: ${findings.length} secret reference(s) in the build output.`,
    );
    process.exit(1);
  }
  console.log(
    `NFR-32: no secret references${canary ? ' or canary value' : ''} in ${dir}.`,
  );
}

if (resolve(process.argv[1] ?? '') === fileURLToPath(import.meta.url)) {
  main(
    process.argv[2] ?? 'dist',
    process.env.NFR32_CANARY,
    isCI(process.env.CI),
  );
}

/** CI is set by GitHub Actions and most CI systems; '', '0' and 'false' mean "not CI". */
function isCI(value: string | undefined): boolean {
  return !!value && !['0', 'false'].includes(value.trim().toLowerCase());
}
