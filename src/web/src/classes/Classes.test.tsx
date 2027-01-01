import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import { BrowserRouter } from 'react-router';
import { describe, expect, it } from 'vitest';
import { classResult } from '../test/classResult';
import { Classes } from './Classes';

const classes = [
  classResult(),
  classResult({ school: 'Schule Ä', grade: '7/8', class: '' }),
];
const renderAt = (path: string, data = classes) => {
  window.history.replaceState(null, '', path);
  render(<Classes classes={data} />, { wrapper: BrowserRouter });
};
const cell = (name: string) => screen.findByRole('gridcell', { name });
const heading = (name: string) => screen.findByRole('heading', { name });
const headingOf7A = 'schule-a 7a';

describe('Classes', () => {
  it('says that there are no finished responses yet', () => {
    renderAt('/', []);

    expect(
      screen.getByText('Es gibt noch keine beendeten Antworten.'),
    ).toBeInTheDocument();
    expect(screen.queryByRole('grid')).not.toBeInTheDocument();
  });

  it('opens the answers of a class at its own URL', async () => {
    renderAt('/');

    fireEvent.click(await cell('7A'));

    expect(await heading(headingOf7A)).toHaveFocus();
    expect(window.location.pathname + window.location.search).toBe(
      '/class?school=schule-a&grade=7&class=a',
    );
    expect(screen.queryByRole('grid')).toBeNull();
    expect(await screen.findByText('0 von 12')).toBeVisible();
  });

  it('goes back to the class table and the opened class', async () => {
    renderAt('/class?school=SCHULE-A&grade=7&class=A');

    fireEvent.click(
      await screen.findByRole('link', { name: /Zurück zur Klassenauswahl/ }),
    );

    await waitFor(async () => expect(await cell('7A')).toHaveFocus());
    expect(window.location.pathname).toBe('/');
  });

  it.each([
    [
      'the link',
      () =>
        fireEvent.click(
          screen.getByRole('link', { name: /Zurück zur Klassenauswahl/ }),
        ),
    ],
    ['the browser', () => act(() => window.history.back())],
  ])('keeps the search of the class table with %s', async (_, goBack) => {
    renderAt('/?search=7a');
    fireEvent.click(await cell('7A'));
    await heading(headingOf7A);

    goBack();

    expect(await cell('7A')).toBeVisible();
    expect(screen.queryByRole('gridcell', { name: '7/8' })).toBeNull();
    expect(window.location.search).toBe('?search=7a');
  });

  it('opens a linked class with empty and encoded keys', async () => {
    renderAt('/class?school=Schule%20%C3%84&grade=7%2F8&class=');

    expect(await heading('Schule Ä 7/8')).toBeVisible();
  });

  it('says that a class has no finished responses', async () => {
    renderAt('/class?school=schule-a&grade=9&class=z');

    expect(
      await screen.findByText(
        'Für diese Klasse gibt es keine beendeten Antworten.',
      ),
    ).toBeVisible();
  });

  it('shows no result and no report for a class with only unfinished responses', async () => {
    renderAt('/class?school=schule-a&grade=9&class=c', [
      classResult({
        grade: '9',
        class: 'c',
        finishedResponses: 0,
        unfinishedResponses: 3,
      }),
    ]);

    expect(
      await screen.findByText(
        'Für diese Klasse gibt es keine beendeten Antworten.',
      ),
    ).toBeVisible();
    expect(screen.queryByText('0 von 0')).toBeNull();
    expect(screen.queryByRole('button', { name: /Bericht/ })).toBeNull();
  });
});
