import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { BrowserRouter } from 'react-router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ClassSelection } from './ClassSelection';

const classes = [
  {
    school: 'schule-a',
    grade: '10',
    class: 'a',
    finishedResponses: 9,
    unfinishedResponses: 2,
  },
  {
    school: 'schule-a',
    grade: '5',
    class: 'b',
    finishedResponses: 11,
    unfinishedResponses: 0,
  },
  {
    school: 'schule-a',
    grade: '5',
    class: 'a',
    finishedResponses: 24,
    unfinishedResponses: 10,
  },
  {
    school: 'schule-b',
    grade: '8',
    class: 'c',
    finishedResponses: 100,
    unfinishedResponses: 1,
  },
];

const cell = (name: string) => screen.getByRole('gridcell', { name });
const queryCell = (name: string) => screen.queryByRole('gridcell', { name });
const sortBy = (name: string) =>
  fireEvent.click(screen.getByRole('columnheader', { name }));
const renderTable = (rows = classes) => {
  const onOpen = vi.fn();
  render(<ClassSelection classes={rows} onOpen={onOpen} />, {
    wrapper: BrowserRouter,
  });
  return onOpen;
};

function search(text: string) {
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

const setQuery = (query: string) =>
  window.history.replaceState(null, '', `/${query}`);
const query = () =>
  Object.fromEntries(new URLSearchParams(window.location.search));

describe('ClassSelection', () => {
  beforeEach(() => setQuery(''));

  it('shows every class with its school and numbers of finished and unfinished responses', () => {
    renderTable();

    const row = cell('8C').closest<HTMLElement>('[role=row]')!;
    expect(within(row).getByText('schule-b')).toBeInTheDocument();
    expect(within(row).getByText('100')).toBeInTheDocument();
    expect(within(row).getByText('1')).toBeInTheDocument();
  });

  it('sorts classes by their number, then by their letter', () => {
    renderTable();

    sortBy('Klasse');

    expect(column(1)).toEqual(['5A', '5B', '8C', '10A']);
  });

  it.each([
    ['Beendete Teilnehmende', 2, ['9', '11', '24', '100']],
    ['Nicht beendete Teilnehmende', 3, ['0', '1', '2', '10']],
  ])('sorts %s as numbers', (name, index, expected) => {
    renderTable();

    sortBy(name);

    expect(column(index)).toEqual(expected);
  });

  it('shows the search after loading and after leaving it empty', () => {
    renderTable();
    const input = screen.getByRole('searchbox');
    expect(input).toBeVisible();

    fireEvent.focus(input);
    fireEvent.blur(input);

    expect(input).toBeVisible();
    expect(input).not.toHaveAttribute('tabindex', '-1');
  });

  it('focuses the search after loading', () => {
    renderTable();

    expect(screen.getByRole('searchbox')).toHaveFocus();
  });

  it('focuses the search if the last opened class is not listed', () => {
    render(
      <ClassSelection
        classes={classes}
        lastOpened={{ school: 'schule-c', grade: '6', class: 'a' }}
        onOpen={vi.fn()}
      />,
      { wrapper: BrowserRouter },
    );

    expect(screen.getByRole('searchbox')).toHaveFocus();
  });

  it('focuses the last opened class instead of the search', async () => {
    render(
      <ClassSelection
        classes={classes}
        lastOpened={classes[3]}
        onOpen={vi.fn()}
      />,
      { wrapper: BrowserRouter },
    );

    await waitFor(() => expect(cell('8C')).toHaveFocus());
  });

  it('clears the search', async () => {
    setQuery('?search=8c');
    renderTable();
    expect(column(1)).toEqual(['8C']);

    fireEvent.click(screen.getByRole('button', { name: 'Löschen' }));

    await waitFor(() => expect(column(1)).toHaveLength(classes.length));
    expect(query()).toEqual({});
  });

  it('offers no export', () => {
    renderTable();

    expect(screen.queryByRole('button', { name: /Export/ })).toBeNull();
  });

  it('filters by the class as shown', async () => {
    renderTable();

    search('8c');

    await waitFor(() => expect(queryCell('10A')).toBeNull());
    expect(cell('8C')).toBeInTheDocument();
  });

  it('keeps search, filter and sorting in the URL', async () => {
    renderTable();

    search('schule-a 5');
    await waitFor(() => expect(query()).toEqual({ search: 'schule-a 5' }));

    sortBy('Klasse');
    fireEvent.click(screen.getByRole('button', { name: /Filter/ }));
    fireEvent.change(await screen.findByPlaceholderText('Wert filtern'), {
      target: { value: 'a' },
    });
    await waitFor(() =>
      expect(query()).toEqual({
        search: 'schule-a 5',
        sort: 'class',
        order: 'asc',
        filter: 'school',
        operator: 'contains',
        value: 'a',
      }),
    );
  });

  it.each([
    ['?search=schule-a+5', ['5B', '5A']],
    ['?sort=class&order=desc', ['10A', '8C', '5B', '5A']],
    ['?filter=school&operator=equals&value=schule-b', ['8C']],
    ['?filter=class&operator=isAnyOf&value=5A&value=10A', ['10A', '5A']],
    ['?filter=finishedResponses&operator=%3E&value=20', ['5A', '8C']],
    ['?filter=unfinishedResponses&operator=%3E&value=1', ['10A', '5A']],
    ['?sort=unfinishedResponses&order=desc', ['5A', '10A', '8C', '5B']],
  ])('starts with %s', (query, expected) => {
    setQuery(query);

    renderTable();

    expect(column(1)).toEqual(expected);
  });

  it.each([
    '?filter=school&operator=unknown&value=x',
    '?filter=constructor&operator=contains',
    '?sort=x',
  ])('ignores the invalid query %s', (query) => {
    setQuery(query);

    renderTable();

    expect(column(1)).toHaveLength(classes.length);
  });

  it('opens the clicked class', () => {
    const onOpen = renderTable();

    fireEvent.click(cell('8C'));

    expect(onOpen).toHaveBeenCalledExactlyOnceWith(
      expect.objectContaining({ school: 'schule-b', grade: '8', class: 'c' }),
    );
  });

  it('opens the focused class with the keyboard', () => {
    const onOpen = renderTable();

    fireEvent.keyDown(cell('5B'), { key: 'Enter' });

    expect(onOpen).toHaveBeenCalledExactlyOnceWith(
      expect.objectContaining({ grade: '5', class: 'b' }),
    );
  });

  it('can open a class without school, grade and class', () => {
    const row = {
      school: '',
      grade: '',
      class: '',
      finishedResponses: 1,
      unfinishedResponses: 0,
    };
    const onOpen = renderTable([row]);

    fireEvent.click(cell('ohne Klassenangabe'));

    expect(onOpen).toHaveBeenCalledExactlyOnceWith(
      expect.objectContaining({ school: '', grade: '', class: '' }),
    );
  });

  it('tells classes of a school with the same label apart', () => {
    renderTable([
      {
        school: 'schule-a',
        grade: '',
        class: '7a',
        finishedResponses: 1,
        unfinishedResponses: 0,
      },
      {
        school: 'schule-a',
        grade: '7',
        class: 'a',
        finishedResponses: 2,
        unfinishedResponses: 0,
      },
      {
        school: 'schule-b',
        grade: '7',
        class: 'a',
        finishedResponses: 3,
        unfinishedResponses: 0,
      },
    ]);

    expect(
      cell('7A (Klassenstufe: ohne Angabe, Klasse: 7a)'),
    ).toBeInTheDocument();
    expect(cell('7A (Klassenstufe: 7, Klasse: a)')).toBeInTheDocument();
    expect(cell('7A')).toBeInTheDocument();
  });
});
