import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { ClassSelection } from './ClassSelection';

const classes = [
  { school: 'schule-a', grade: '10', class: 'a', finishedResponses: 9 },
  { school: 'schule-a', grade: '5', class: 'b', finishedResponses: 11 },
  { school: 'schule-a', grade: '5', class: 'a', finishedResponses: 24 },
  { school: 'schule-b', grade: '8', class: 'c', finishedResponses: 100 },
];

const cell = (name: string) => screen.getByRole('gridcell', { name });
const queryCell = (name: string) => screen.queryByRole('gridcell', { name });
const sortBy = (name: string) =>
  fireEvent.click(screen.getByRole('columnheader', { name }));
const renderTable = (rows = classes) => {
  const onOpen = vi.fn();
  render(<ClassSelection classes={rows} onOpen={onOpen} />);
  return onOpen;
};

function search(text: string) {
  fireEvent.click(screen.getByRole('button', { name: 'Suchen' }));
  fireEvent.change(screen.getByRole('searchbox'), {
    target: { value: text },
  });
}

/** The cells of one column from top to bottom. */
const column = (index: number) =>
  screen
    .getAllByRole('row')
    .map((row) => within(row).queryAllByRole('gridcell')[index]?.textContent)
    .filter((text) => text !== undefined);

describe('ClassSelection', () => {
  it('shows every class with its school and number of finished responses', () => {
    renderTable();

    const row = cell('8C').closest<HTMLElement>('[role=row]')!;
    expect(within(row).getByText('schule-b')).toBeInTheDocument();
    expect(within(row).getByText('100')).toBeInTheDocument();
  });

  it('sorts classes by their number, then by their letter', () => {
    renderTable();

    sortBy('Klasse');

    expect(column(1)).toEqual(['5A', '5B', '8C', '10A']);
  });

  it('sorts the finished responses as numbers', () => {
    renderTable();

    sortBy('Beendete Antworten');

    expect(column(2)).toEqual(['9', '11', '24', '100']);
  });

  it('filters by the class as shown', async () => {
    renderTable();

    search('8c');

    await waitFor(() => expect(queryCell('10A')).toBeNull());
    expect(cell('8C')).toBeInTheDocument();
  });

  it('opens the clicked class', () => {
    const onOpen = renderTable();

    fireEvent.click(cell('8C'));

    expect(onOpen).toHaveBeenCalledExactlyOnceWith(
      expect.objectContaining({ school: 'schule-b', grade: '8', class: 'c' }),
      'Schule: schule-b, Klasse: 8C',
    );
  });

  it('opens the focused class with the keyboard', () => {
    const onOpen = renderTable();

    fireEvent.keyDown(cell('5B'), { key: 'Enter' });

    expect(onOpen).toHaveBeenCalledExactlyOnceWith(
      expect.objectContaining({ grade: '5', class: 'b' }),
      'Schule: schule-a, Klasse: 5B',
    );
  });

  it('can open a class without school, grade and class', () => {
    const row = { school: '', grade: '', class: '', finishedResponses: 1 };
    const onOpen = renderTable([row]);

    fireEvent.click(cell('ohne Klassenangabe'));

    expect(onOpen).toHaveBeenCalledExactlyOnceWith(
      expect.objectContaining({ school: '', grade: '', class: '' }),
      'Schule: ohne Angabe, Klasse: ohne Klassenangabe',
    );
  });

  it('tells classes of a school with the same label apart', () => {
    renderTable([
      { school: 'schule-a', grade: '', class: '7a', finishedResponses: 1 },
      { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 2 },
      { school: 'schule-b', grade: '7', class: 'a', finishedResponses: 3 },
    ]);

    expect(
      cell('7A (Klassenstufe: ohne Angabe, Klasse: 7a)'),
    ).toBeInTheDocument();
    expect(cell('7A (Klassenstufe: 7, Klasse: a)')).toBeInTheDocument();
    expect(cell('7A')).toBeInTheDocument();
  });
});
