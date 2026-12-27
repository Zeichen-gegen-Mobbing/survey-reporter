import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { describe, expect, it } from 'vitest';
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
const selection = () =>
  screen.getByRole('status', { name: 'Ausgewählte Klasse' });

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
    render(<ClassSelection classes={classes} />);

    const row = cell('8C').closest<HTMLElement>('[role=row]')!;
    expect(within(row).getByText('schule-b')).toBeInTheDocument();
    expect(within(row).getByText('100')).toBeInTheDocument();
  });

  it('sorts classes by their number, then by their letter', () => {
    render(<ClassSelection classes={classes} />);

    sortBy('Klasse');

    expect(column(1)).toEqual(['5A', '5B', '8C', '10A']);
  });

  it('sorts the finished responses as numbers', () => {
    render(<ClassSelection classes={classes} />);

    sortBy('Beendete Antworten');

    expect(column(2)).toEqual(['9', '11', '24', '100']);
  });

  it('filters by the class as shown', async () => {
    render(<ClassSelection classes={classes} />);

    search('8c');

    await waitFor(() => expect(queryCell('10A')).toBeNull());
    expect(cell('8C')).toBeInTheDocument();
  });

  it('selects the clicked class and changes the selection', () => {
    render(<ClassSelection classes={classes} />);

    fireEvent.click(cell('8C'));
    expect(selection()).toHaveTextContent('schule-b');
    expect(selection()).toHaveTextContent('8C');
    expect(selection()).toHaveTextContent('100');

    fireEvent.click(cell('5A'));
    expect(selection()).toHaveTextContent('5A');
    expect(selection()).not.toHaveTextContent('8C');
  });

  it('selects the focused class with the keyboard', () => {
    render(<ClassSelection classes={classes} />);

    fireEvent.keyDown(cell('8C'), { key: ' ', shiftKey: true });

    expect(selection()).toHaveTextContent('8C');
  });

  it('keeps the selected class when a filter hides it', async () => {
    render(<ClassSelection classes={classes} />);
    fireEvent.click(cell('8C'));

    search('schule-a');

    await waitFor(() => expect(queryCell('8C')).toBeNull());
    expect(selection()).toHaveTextContent('8C');
  });

  it('can select a class without school, grade and class', () => {
    render(
      <ClassSelection
        classes={[{ school: '', grade: '', class: '', finishedResponses: 1 }]}
      />,
    );

    fireEvent.click(cell('ohne Klassenangabe'));

    expect(selection()).toHaveTextContent('ohne Angabe');
    expect(selection()).toHaveTextContent('ohne Klassenangabe');
  });

  it('tells classes of a school with the same label apart', () => {
    render(
      <ClassSelection
        classes={[
          { school: 'schule-a', grade: '', class: '7a', finishedResponses: 1 },
          { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 2 },
          { school: 'schule-b', grade: '7', class: 'a', finishedResponses: 3 },
        ]}
      />,
    );

    expect(
      cell('7A (Klassenstufe: ohne Angabe, Klasse: 7a)'),
    ).toBeInTheDocument();
    expect(cell('7A (Klassenstufe: 7, Klasse: a)')).toBeInTheDocument();
    expect(cell('7A')).toBeInTheDocument();
  });
});
