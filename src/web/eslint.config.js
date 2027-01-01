import js from '@eslint/js';
import prettier from 'eslint-config-prettier';
import reactHooks from 'eslint-plugin-react-hooks';
import reactRefresh from 'eslint-plugin-react-refresh';
import { defineConfig, globalIgnores } from 'eslint/config';
import globals from 'globals';
import tseslint from 'typescript-eslint';

// NFR-32: Vite inlines every import.meta.env value the code reads into the bundle.
// Only Vite's built-in values and these public settings may be read. Never add secrets.
const allowedEnv = [
  'MODE',
  'DEV',
  'PROD',
  'SSR',
  'BASE_URL',
  'VITE_API_BASE_URL',
  'VITE_AUTH_AUTHORITY',
  'VITE_AUTH_CLIENT_ID',
  'VITE_AUTH_API_SCOPE',
  'VITE_AUTH_KNOWN_AUTHORITIES',
  'VITE_IMPRESSUM_URL',
];
const importMetaEnv =
  "MemberExpression[object.type='MetaProperty'][object.meta.name='import'][property.name='env']";
const envMessage = `Only ${allowedEnv.join(', ')} may be read from import.meta.env (NFR-32). Public settings can be added to allowedEnv in eslint.config.js, secrets never.`;

export default defineConfig([
  globalIgnores([
    'dist',
    'playwright-report',
    'test-results',
    'src/api/schema.d.ts',
  ]),
  {
    files: ['**/*.{js,ts,tsx}'],
    extends: [js.configs.recommended, tseslint.configs.recommended],
  },
  {
    files: ['src/**/*.{ts,tsx}'],
    extends: [reactHooks.configs.flat.recommended, reactRefresh.configs.vite],
    languageOptions: { globals: globals.browser },
    rules: {
      'no-restricted-syntax': [
        'error',
        {
          // import.meta.env.SOME_NAME with a name that is not allowed
          selector: `MemberExpression[computed=false]:has(> ${importMetaEnv}.object):not([property.name=/^(${allowedEnv.join('|')})$/])`,
          message: envMessage,
        },
        {
          // import.meta.env['SOME_NAME']
          selector: `MemberExpression[computed=true]:has(> ${importMetaEnv}.object)`,
          message: envMessage,
        },
        {
          // import.meta.env as a whole object (destructuring, Object.keys, ...)
          selector: `${importMetaEnv}:not(MemberExpression > ${importMetaEnv}.object)`,
          message: envMessage,
        },
      ],
    },
  },
  {
    // Test files are never bundled, so the import.meta.env allowlist doesn't apply.
    files: ['src/**/*.test.{ts,tsx}'],
    rules: { 'no-restricted-syntax': 'off' },
  },
  {
    files: ['*.{js,ts}', 'config/**/*.ts', 'e2e/**/*.ts'],
    languageOptions: { globals: globals.node },
  },
  prettier,
]);
