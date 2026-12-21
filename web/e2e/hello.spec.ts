import { expect, test } from '@playwright/test';

test('shows the greeting from the API (web -> API -> core)', async ({
  page,
}) => {
  await page.goto('/');

  await expect(
    page.getByRole('heading', { name: 'Umfrageauswertung' }),
  ).toBeVisible();
  await expect(page.getByText('Hallo Welt!')).toBeVisible();
});
