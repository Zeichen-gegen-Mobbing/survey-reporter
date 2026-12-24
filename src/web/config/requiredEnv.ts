import type { Plugin } from 'vite';

/** The names in `names` that have no value (missing, empty or only whitespace) in `env`. */
export function missingSettings(
  names: readonly string[],
  env: Record<string, string | undefined>,
): string[] {
  return names.filter((name) => !env[name]?.trim());
}

/**
 * Fails `vite build` if a required build-time setting is missing, so no bundle without them can be deployed.
 * The dev server and tests are not checked; they read .env.development or set what they need.
 */
export function requireEnv(names: readonly string[]): Plugin {
  return {
    name: 'require-env',
    configResolved(config) {
      if (config.command !== 'build') {
        return;
      }
      const missing = missingSettings(names, config.env);
      if (missing.length > 0) {
        throw new Error(
          `Missing build settings: ${missing.join(', ')}. See README.md (Build and test).`,
        );
      }
    },
  };
}
