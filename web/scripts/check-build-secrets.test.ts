// @vitest-environment node
import { mkdtempSync, mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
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
    writeFileSync(join(dir, 'assets', 'app.js'), 'x="client_secret"');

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
