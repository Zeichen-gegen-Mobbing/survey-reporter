// @vitest-environment node
import { build, type Rolldown } from 'vite';
import { afterAll, beforeAll, describe, expect, it, vi } from 'vitest';

describe('production build', () => {
  beforeAll(() => {
    vi.stubEnv('VITE_AUTH_AUTHORITY', 'https://login.example.invalid/tenant');
    vi.stubEnv('VITE_AUTH_CLIENT_ID', '[CLIENT_ID]');
    vi.stubEnv('VITE_AUTH_API_SCOPE', '[API_SCOPE]');
    vi.stubEnv('VITE_IMPRESSUM_URL', 'https://example.invalid/impressum/');
    vi.stubEnv('NODE_ENV', 'production');
  });
  afterAll(() => {
    vi.unstubAllEnvs();
  });

  it('ships the license of the font', { timeout: 60_000 }, async () => {
    const result = await build({ logLevel: 'silent', build: { write: false } });

    const [{ output }] = [result].flat() as Rolldown.RolldownOutput[];
    const licenses = output.find((file) => file.fileName === 'licenses.txt');

    expect(licenses?.type === 'asset' && licenses.source).toContain(
      'SIL OPEN FONT LICENSE',
    );
  });
});
