import {
  getGridNumericOperators,
  getGridStringOperators,
  type GridFilterModel,
  type GridSortModel,
} from '@mui/x-data-grid';
import { useState } from 'react';
import { useSearchParams } from 'react-router';

const text = getGridStringOperators().map(({ value }) => value);
const number = getGridNumericOperators().map(({ value }) => value);
/** The columns that the URL may name, with their filter operators. */
const operators = new Map([
  ['school', text],
  ['class', text],
  ['finishedResponses', number],
  ['unfinishedResponses', number],
]);

function readFilter(query: URLSearchParams): GridFilterModel {
  const field = query.get('filter') ?? '';
  const operator = query.get('operator') ?? '';
  const value =
    operator === 'isAnyOf'
      ? query.getAll('value')
      : (query.get('value') ?? undefined);
  return {
    // The grid throws for an unknown operator.
    items: operators.get(field)?.includes(operator)
      ? [{ field, operator, value }]
      : [],
    quickFilterValues: query.get('search')?.split(' ').filter(Boolean) ?? [],
  };
}

function readSort(query: URLSearchParams): GridSortModel {
  const field = query.get('sort');
  return field && operators.has(field)
    ? [{ field, sort: query.get('order') === 'desc' ? 'desc' : 'asc' }]
    : [];
}

/** Keeps the search, filter and sorting of the class table in the query parameters. */
export function useTableQuery() {
  const [query, setQuery] = useSearchParams();
  const [initialState] = useState(() => ({
    filter: { filterModel: readFilter(query) },
    sorting: { sortModel: readSort(query) },
  }));

  const update = (values: Record<string, string[]>) =>
    setQuery(
      (previous) => {
        const next = new URLSearchParams(previous);
        for (const [name, all] of Object.entries(values)) {
          next.delete(name);
          all.forEach((value) => next.append(name, value));
        }
        return next;
      },
      { replace: true },
    );

  return {
    initialState,
    onFilterModelChange: ({ items, quickFilterValues }: GridFilterModel) => {
      const [item] = items;
      const search = quickFilterValues?.join(' ');
      update({
        search: search ? [search] : [],
        filter: item ? [item.field] : [],
        operator: item ? [item.operator] : [],
        value: [item?.value ?? []].flat().map(String),
      });
    },
    onSortModelChange: ([item]: GridSortModel) =>
      update({
        sort: item ? [item.field] : [],
        order: item?.sort ? [item.sort] : [],
      }),
  };
}
