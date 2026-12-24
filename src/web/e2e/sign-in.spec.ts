import { expect, test, type Page } from '@playwright/test';

// Sign-in runs through MSAL against the local mock issuer (scripts/mock-issuer.mjs), not Entra ID.
// The mock signs in a synthetic persona; these tests choose it on the authorize request.
async function signInAs(page: Page, persona: string) {
  await page.route('**/mock-issuer/authorize?**', (route) =>
    route.continue({ url: `${route.request().url()}&persona=${persona}` }),
  );
  await page.goto('/');
  await expect(
    page.getByText('Bitte melde dich mit deinem Arbeitskonto an.'),
  ).toBeVisible();
  await page.getByRole('button', { name: 'Anmelden' }).click();
}

test('a Social Visionary signs in and out (web -> API)', async ({ page }) => {
  await signInAs(page, 'social-visionary');

  await expect(
    page.getByText('Angemeldet als Test Social Visionary'),
  ).toBeVisible();

  await page.getByRole('button', { name: 'Abmelden' }).click();
  await expect(page.getByRole('button', { name: 'Anmelden' })).toBeVisible();
});

test('a user without the role sees that the account has no access', async ({
  page,
}) => {
  await signInAs(page, 'no-role');

  await expect(page.getByRole('alert')).toContainText(
    'Dein Konto no-role@example.invalid ist nicht für die Umfrageauswertung freigeschaltet.',
  );
});

test('a user who is not assigned sees that the account has no access', async ({
  page,
}) => {
  await signInAs(page, 'unassigned');

  await expect(page.getByRole('alert')).toContainText(
    'Dein Konto ist nicht für die Umfrageauswertung freigeschaltet.',
  );
});
