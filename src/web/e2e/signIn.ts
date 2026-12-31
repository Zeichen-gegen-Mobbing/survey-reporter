import type { Page } from '@playwright/test';

// Sign-in runs through MSAL against the local mock issuer (scripts/mock-issuer.mjs), not Entra ID.
// The mock signs in a synthetic persona; the tests choose it on the authorize request.
export async function signInAs(page: Page, persona: string, path = '/') {
  await page.route('**/mock-issuer/authorize?**', (route) =>
    route.continue({ url: `${route.request().url()}&persona=${persona}` }),
  );
  // The app forwards to the sign-in page by itself, which can interrupt waiting for the load event.
  await page.goto(path, { waitUntil: 'commit' });
}
