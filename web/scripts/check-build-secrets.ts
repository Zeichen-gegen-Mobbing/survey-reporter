// NFR-32: the LamaPoll API key must never reach the client.
// Scans the frontend build output for references to the API key or other secrets.
// It can't detect the key value itself (LamaPoll keys have no known pattern); the
// main protection is that the frontend never receives the key.
import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const secretPatterns: { name: string; pattern: RegExp }[] = [
  { name: 'API key reference', pattern: /api[_-]?key/i },
  { name: 'LamaPoll key reference', pattern: /lama_*poll[\w.:-]*key/i },
  { name: 'Key Vault reference', pattern: /@Microsoft\.KeyVault/i },
  { name: 'Key Vault URL', pattern: /\.vault\.azure\.net/i },
  { name: 'Storage account key', pattern: /AccountKey=/i },
  { name: 'Client secret', pattern: /client[_-]?secret/i },
  { name: 'Private key', pattern: /-----BEGIN [A-Z ]*PRIVATE KEY-----/ },
];

export interface Finding {
  file: string;
  name: string;
  match: string;
}

export function findSecretReferences(
  content: string,
): { name: string; match: string }[] {
  return secretPatterns.flatMap(({ name, pattern }) => {
    const match = pattern.exec(content);
    return match ? [{ name, match: match[0] }] : [];
  });
}

export function scanDirectory(dir: string): Finding[] {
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
    findSecretReferences(readFileSync(path, 'utf8')).map((finding) => ({
      file: relative(dir, path),
      ...finding,
    })),
  );
}

function main(dir: string): void {
  const findings = scanDirectory(dir);
  for (const { file, name, match } of findings) {
    console.error(`${file}: ${name} ("${match}")`);
  }
  if (findings.length > 0) {
    console.error(
      `NFR-32: ${findings.length} secret reference(s) in the build output.`,
    );
    process.exit(1);
  }
  console.log(`NFR-32: no secret references in ${dir}.`);
}

if (resolve(process.argv[1] ?? '') === fileURLToPath(import.meta.url)) {
  main(process.argv[2] ?? 'dist');
}
