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

test('a Social Visionary signs in, sees the classes and signs out (web -> API -> LamaPoll)', async ({
  page,
}) => {
  await signInAs(page, 'social-visionary');

  await expect(
    page.getByText('Angemeldet als Test Social Visionary'),
  ).toBeVisible();
  // Synthetic data of the fake LamaPoll API (scripts/fake-lamapoll.mjs); unfinished responses don't count.
  await expect(page.getByRole('row')).toHaveText([
    'SchuleKlassenstufeKlasseBeendete Antworten',
    'schule-a7a24',
    'schule-a7b21',
    'schule-a10a19',
    'schule-b8ohne Angabe12',
    'schule-b9d3',
  ]);

  await page.getByRole('button', { name: 'Abmelden' }).click();
  await expect(page.getByRole('button', { name: 'Anmelden' })).toBeVisible();
});

test('a Social Visionary selects a school and one of its classes', async ({
  page,
}) => {
  await signInAs(page, 'social-visionary');

  await page.getByLabel('Schule').selectOption('schule-a');
  // Offered are only classes of this school with finished responses.
  await expect(page.getByLabel('Klasse').getByRole('option')).toHaveText([
    'Alle Klassen',
    '7A',
    '7B',
    '10A',
  ]);
  await page.getByLabel('Klasse').selectOption('10A');

  await expect(
    page.getByRole('heading', { name: 'Ausgewählte Klasse' }),
  ).toBeVisible();
  await expect(page.getByRole('definition')).toHaveText([
    'schule-a',
    '10A',
    '19',
  ]);
  await expect(
    page.getByRole('region', { name: 'Mobbing-Situationen' }),
  ).toContainText('6 von 19 beendeten Antworten erfüllen alle fünf Kriterien.');
  await expect(page.getByRole('row')).toContainText([
    'Kriterium',
    '11 von 19',
    '9 von 19',
    '6 von 19',
    '9 von 19',
    '9 von 19',
  ]);
});

test('a small class has no bullying count', async ({ page }) => {
  await signInAs(page, 'social-visionary');

  await page.getByLabel('Schule').selectOption('schule-b');
  await page.getByLabel('Klasse').selectOption('9D');

  await expect(
    page.getByRole('region', { name: 'Mobbing-Situationen' }),
  ).toContainText('Bei weniger als 5 beendeten Antworten');
  await expect(page.getByRole('table')).toHaveCount(0);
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
