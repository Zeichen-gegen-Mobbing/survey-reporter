// @vitest-environment node
import type { ResolvedConfig } from 'vite';
import { describe, expect, it } from 'vitest';
import { missingSettings, requireEnv } from './requiredEnv.ts';

const names = ['VITE_A', 'VITE_B'];

function resolved(command: 'build' | 'serve', env: Record<string, string>) {
  return { command, env } as unknown as ResolvedConfig;
}

function check(command: 'build' | 'serve', env: Record<string, string>) {
  const plugin = requireEnv(names);
  const hook = plugin.configResolved as (config: ResolvedConfig) => void;
  return () => hook(resolved(command, env));
}

describe('missingSettings', () => {
  it('lists missing and blank settings', () => {
    expect(missingSettings(names, { VITE_A: '  ' })).toEqual([
      'VITE_A',
      'VITE_B',
    ]);
  });

  it('is empty when every setting has a value', () => {
    expect(missingSettings(names, { VITE_A: 'a', VITE_B: 'b' })).toEqual([]);
  });
});

describe('requireEnv', () => {
  it('fails the build without the settings and names them', () => {
    expect(check('build', { VITE_A: 'a' })).toThrow(/VITE_B/);
  });

  it('passes the build with every setting', () => {
    expect(check('build', { VITE_A: 'a', VITE_B: 'b' })).not.toThrow();
  });

  it('does not check the dev server or tests', () => {
    expect(check('serve', {})).not.toThrow();
  });
});
