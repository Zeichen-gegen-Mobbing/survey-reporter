import { expect, test, type Page } from '@playwright/test';

// Sign-in runs through MSAL against the local mock issuer (scripts/mock-issuer.mjs), not Entra ID.
// The mock signs in a synthetic persona; these tests choose it on the authorize request.
async function signInAs(page: Page, persona: string, path = '/') {
  await page.route('**/mock-issuer/authorize?**', (route) =>
    route.continue({ url: `${route.request().url()}&persona=${persona}` }),
  );
  // The app forwards to the sign-in page by itself, which can interrupt waiting for the load event.
  await page.goto(path, { waitUntil: 'commit' });
}

test('a Social Visionary signs in, sees the classes, logs out and signs in again (web -> API -> LamaPoll)', async ({
  page,
}) => {
  await signInAs(page, 'social-visionary');

  await expect(
    page.getByText('Test Social Visionary', { exact: true }),
  ).toBeVisible();
  await expect(
    page.getByText('social-visionary@example.invalid'),
  ).toBeVisible();
  await expect(page.getByRole('gridcell', { name: '10A' })).toBeVisible();

  await page.getByRole('button', { name: 'Abmelden' }).click();
  const loggedOut = page.getByRole('heading', { name: 'Du bist abgemeldet' });
  await expect(loggedOut).toBeVisible();
  await page.reload();
  await expect(loggedOut).toBeVisible();

  await page.getByRole('button', { name: 'Anmelden' }).click();
  await expect(page.getByRole('gridcell', { name: '10A' })).toBeVisible();
});

test('a Social Visionary opens a class, filters the answers and goes back', async ({
  page,
}) => {
  await signInAs(page, 'social-visionary');

  await page.getByRole('button', { name: 'Suchen' }).click();
  await page.getByRole('searchbox').fill('10a');
  await expect(page.getByRole('gridcell', { name: '7A' })).toBeHidden();
  await expect(page).toHaveURL('/?search=10a');
  await page.getByRole('gridcell', { name: '10A' }).click();

  // Synthetic data of the fake LamaPoll API (scripts/fake-lamapoll.mjs).
  await expect(
    page.getByRole('heading', {
      name: 'schule-a 10a',
    }),
  ).toBeVisible();
  await expect(
    page.getByText('6 von 19 erfüllen alle fünf Kriterien'),
  ).toBeVisible();
  await expect(page).toHaveURL('/class?school=schule-a&grade=10&class=a');

  await page.getByRole('slider', { name: /mindestens/ }).press('End');
  const nearMiss = page.getByRole('gridcell', { name: /^4 von 5/ }).first();
  await expect(nearMiss).toBeHidden();
  await page.getByRole('slider', { name: /mindestens/ }).press('Home');
  await expect(nearMiss).toBeVisible();

  await page.getByRole('button', { name: 'Filter', exact: true }).click();
  await page.getByRole('combobox', { name: 'Spalten' }).click();
  await page.getByRole('option', { name: 'Machtungleichgewicht' }).click();
  await page.getByRole('combobox', { name: 'Wert' }).click();
  await page.getByRole('option', { name: 'Merkmale? älter' }).click();
  await page.keyboard.press('Escape');
  await expect(nearMiss).toBeHidden();
  await expect(
    page.getByRole('gridcell', { name: /älter, beliebter/ }).first(),
  ).toBeVisible();

  await page.goBack();
  await expect(page.getByRole('gridcell', { name: '10A' })).toBeVisible();
  await expect(page.getByRole('gridcell', { name: '7A' })).toBeHidden();
});

test('a link to a class opens it after sign-in and after a reload', async ({
  page,
}) => {
  const path = '/class?school=schule-b&grade=8&class=';
  const heading = page.getByRole('heading', {
    name: 'schule-b 8',
    exact: true,
  });
  await signInAs(page, 'social-visionary', path);

  await expect(heading).toBeVisible();
  await expect(page).toHaveURL(path);

  await page.reload();
  await expect(heading).toBeVisible();
});

test('a user without the role sees that the account has no access', async ({
  page,
}) => {
  await signInAs(page, 'no-role');

  await expect(page.getByRole('alert')).toContainText(
    'Dein Konto ist nicht für die Umfrageauswertung freigeschaltet.',
  );
  await expect(page.getByText('no-role@example.invalid')).toBeVisible();
});

test('a user who is not assigned sees that the account has no access', async ({
  page,
}) => {
  await signInAs(page, 'unassigned');

  await expect(page.getByRole('alert')).toContainText(
    'Dein Konto ist nicht für die Umfrageauswertung freigeschaltet.',
  );
});
