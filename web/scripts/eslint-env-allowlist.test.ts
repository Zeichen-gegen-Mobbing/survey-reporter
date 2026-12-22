// @vitest-environment node
// NFR-32: Vite inlines every import.meta.env value that the code reads into the bundle.
// ESLint only allows Vite's built-in values and an explicit allowlist of public settings,
// so a secret under an unexpected VITE_* name can't be read (and inlined) by accident.
import { ESLint } from 'eslint';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { beforeAll, describe, expect, it } from 'vitest';

const webDir = dirname(dirname(fileURLToPath(import.meta.url)));
const eslint = new ESLint({ cwd: webDir });

async function envViolations(
  code: string,
  fileName = 'env-example.ts',
): Promise<number> {
  const [result] = await eslint.lintText(code, {
    filePath: join(webDir, 'src', fileName),
  });
  return (result?.messages ?? []).filter(
    (message) => message.ruleId === 'no-restricted-syntax',
  ).length;
}

describe('import.meta.env allowlist', () => {
  // The first lint loads the whole ESLint config (typescript-eslint, React plugins),
  // which can take longer than the default test timeout on a cold run.
  beforeAll(async () => {
    await envViolations('export {};');
  }, 60_000);

  it.each([
    'export const a = import.meta.env.VITE_API_BASE_URL;',
    'export const a = import.meta.env.MODE;',
    'export const a = import.meta.env.DEV;',
    'export const a = import.meta.env.PROD;',
    'export const a = import.meta.env.SSR;',
    'export const a = import.meta.env.BASE_URL;',
  ])('allows %s', async (code) => {
    expect(await envViolations(code)).toBe(0);
  });

  it.each([
    'export const a = import.meta.env.VITE_LP_TOKEN;',
    'export const a = import.meta.env.VITE_LAMAPOLL_API_KEY;',
    "export const a = import.meta.env['VITE_API_BASE_URL'];",
    'export const { VITE_LP_TOKEN } = import.meta.env;',
    'export const env = import.meta.env;',
    'export const keys = Object.keys(import.meta.env);',
  ])('forbids %s', async (code) => {
    expect(await envViolations(code)).toBeGreaterThan(0);
  });
});

describe('import.meta.env in test files', () => {
  it('is not restricted, because tests are never bundled', async () => {
    expect(
      await envViolations(
        'export const a = import.meta.env.VITE_LP_TOKEN;',
        'env-example.test.ts',
      ),
    ).toBe(0);
  }, 60_000);
});
