import { readFile } from 'node:fs/promises';
import { expect, test, type Page } from '@playwright/test';
import { signInAs } from './signIn.ts';

async function downloadReport(page: Page) {
  const downloading = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Bericht herunterladen' }).click();
  const download = await downloading;
  return {
    // WebKit on Linux suggests the name with underscores instead of spaces.
    name: download.suggestedFilename().replaceAll('_', ' '),
    pdf: await readFile(await download.path(), 'latin1'),
  };
}

const pageCount = (pdf: string) => pdf.match(/\/Type \/Page\b/g)?.length;

test('a Social Visionary reviews the free text and downloads the report', async ({
  page,
}) => {
  await signInAs(
    page,
    'social-visionary',
    '/class?school=schule-a&grade=10&class=a',
  );
  await page.getByRole('link', { name: 'Bericht erstellen' }).click();

  // Synthetic data of the fake LamaPoll API (scripts/fake-lamapoll.mjs).
  await expect(
    page.getByRole('heading', { name: 'Freitexte prüfen: schule-a 10a' }),
  ).toBeVisible();
  await expect(page).toHaveURL('/report?school=schule-a&grade=10&class=a');
  const question = page.getByRole('region', {
    name: 'Was möchtest du noch sagen?',
  });
  const answer = question.getByRole('textbox', { name: 'Antwort 1' });
  await answer.selectText();
  await question
    .getByRole('button', { name: /Markierten Text/ })
    .first()
    .click();
  await expect(answer).toHaveValue('[Name entfernt]');
  await page.getByRole('button', { name: 'Antwort weglassen' }).first().click();

  const { name, pdf } = await downloadReport(page);

  expect(name).toBe('Umfrageergebnisse (schule-a, 10a).pdf');
  expect(pdf).toMatch(/^%PDF-/);
  // The title and one page per question that enough pupils answered.
  expect(pageCount(pdf)).toBe(11);
  await expect(page.getByRole('status')).toContainText('wurde heruntergeladen');
});

test('a Social Visionary downloads the report of a small class without a review', async ({
  page,
}) => {
  await signInAs(
    page,
    'social-visionary',
    '/class?school=schule-b&grade=8&class=b',
  );

  const { name, pdf } = await downloadReport(page);

  expect(name).toBe('Umfrageergebnisse (schule-b, 8b).pdf');
  expect(pdf).toMatch(/^%PDF-/);
});

test('the free text of a report is gone after the logout and with the back button', async ({
  page,
}) => {
  const path = '/report?school=schule-a&grade=10&class=a';
  await signInAs(page, 'social-visionary', path);
  const answers = page.getByRole('textbox', { name: /^Antwort/ });
  await answers.first().fill('Bearbeitet');

  await page.getByRole('button', { name: 'Abmelden' }).click();
  const loggedOut = page.getByRole('heading', { name: 'Du bist abgemeldet' });
  await expect(loggedOut).toBeVisible();
  await expect(answers).toHaveCount(0);

  await page.goBack();
  await expect(page).toHaveURL(path);
  await expect(loggedOut).toBeVisible();
  await expect(answers).toHaveCount(0);
});
