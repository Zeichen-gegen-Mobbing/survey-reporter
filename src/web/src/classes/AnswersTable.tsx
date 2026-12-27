import Box from '@mui/material/Box';
import Slider from '@mui/material/Slider';
import {
  DataGrid,
  GridCheckCircleIcon,
  GridCloseIcon,
  GridFilterInputMultipleSingleSelect,
  type GridColDef,
  type GridFilterOperator,
} from '@mui/x-data-grid';
import { useMemo, useState } from 'react';
import { criteria, noAnswer, type Participant } from './bullyingQuestions';
import { localeText, withoutExport } from './dataGrid';

type CheckedCriterion = (typeof criteria)[number];

interface Row extends Participant {
  /** Only for the grid, never shown. */
  id: number;
}

const met = 'erfüllt';
const notMet = 'nicht erfüllt';

const isMet = (row: Row, { key }: CheckedCriterion) =>
  row.metCriteria.includes(key);

const missing = (row: Row, checked: CheckedCriterion[]) =>
  checked.filter((criterion) => !isMet(row, criterion));

/** The questions that the participant was asked, with at least one answer each. */
const answersOf = (row: Row, { questions }: CheckedCriterion) =>
  questions.flatMap(({ shortText, chosen }) => {
    const answers = chosen(row.answers);
    return answers
      ? [{ shortText, answers: answers.length > 0 ? answers : [noAnswer] }]
      : [];
  });

const withQuestion = (shortText: string | undefined, answer: string) =>
  shortText ? `${shortText} ${answer}` : answer;

const filterOptions = ({ questions }: CheckedCriterion) => [
  met,
  notMet,
  ...questions.flatMap(({ shortText, options }) =>
    [...options, noAnswer].map((option) => withQuestion(shortText, option)),
  ),
];

/** The grid's own "is any of" compares with one value per cell, but a cell has several answers. */
const filterOperator = (
  criterion: CheckedCriterion,
): GridFilterOperator<Row> => ({
  value: 'isAnyOf',
  InputComponent: GridFilterInputMultipleSingleSelect,
  getApplyFilterFn: ({ value }: { value?: string[] }) =>
    value?.length
      ? (_, row) =>
          value.includes(isMet(row, criterion) ? met : notMet) ||
          answersOf(row, criterion).some(({ shortText, answers }) =>
            answers.some((answer) =>
              value.includes(withQuestion(shortText, answer)),
            ),
          )
      : null,
});

function criterionColumn(criterion: CheckedCriterion): GridColDef<Row> {
  const { key, name, questions } = criterion;
  const text = questions.map((question) => question.text).join(' / ');
  return {
    field: key,
    headerName: name,
    description: text,
    type: 'singleSelect',
    flex: 1,
    minWidth: 190,
    valueOptions: filterOptions(criterion),
    filterOperators: [filterOperator(criterion)],
    // For search and sorting.
    valueGetter: (_, row) =>
      answersOf(row, criterion)
        .map(({ shortText, answers }) =>
          withQuestion(shortText, answers.join(', ')),
        )
        .join(' '),
    cellClassName: ({ row }) => (isMet(row, criterion) ? 'met' : ''),
    renderHeader: () => (
      <Box sx={{ whiteSpace: 'normal', lineHeight: 1.3 }}>
        <strong>{name}</strong>
        <Box
          sx={{
            color: 'text.secondary',
            fontSize: 12,
            display: '-webkit-box',
            WebkitLineClamp: 4,
            WebkitBoxOrient: 'vertical',
            overflow: 'hidden',
          }}
        >
          {text}
        </Box>
      </Box>
    ),
    renderCell: ({ row }) => (
      <>
        <Box
          sx={{
            display: 'flex',
            alignItems: 'center',
            gap: 0.5,
            color: isMet(row, criterion) ? 'success.dark' : 'text.secondary',
          }}
        >
          {isMet(row, criterion) ? (
            <GridCheckCircleIcon fontSize="small" />
          ) : (
            <GridCloseIcon fontSize="small" />
          )}
          {isMet(row, criterion) ? met : notMet}
        </Box>
        {answersOf(row, criterion).map(({ shortText, answers }) => (
          <div key={shortText ?? key}>
            {shortText && (
              <Box component="span" sx={{ color: 'text.secondary' }}>
                {shortText}{' '}
              </Box>
            )}
            {answers.join(', ')}
          </div>
        ))}
      </>
    ),
  };
}

/** One row per participant with the answers to the questions of each criterion. */
export function AnswersTable({
  participants,
  checkedCriteria,
}: {
  participants: Participant[];
  checkedCriteria: CheckedCriterion[];
}) {
  const total = checkedCriteria.length;
  const [[min = 1, max = total], setRange] = useState<number[]>([1, total]);

  const rows = useMemo(
    () =>
      participants
        .map((participant, id): Row => ({ id, ...participant }))
        .filter(
          ({ metCriteria }) =>
            metCriteria.length >= min && metCriteria.length <= max,
        ),
    [participants, min, max],
  );

  const columns = useMemo<GridColDef<Row>[]>(
    () => [
      {
        field: 'met',
        headerName: 'Erfüllt',
        type: 'number',
        align: 'left',
        headerAlign: 'left',
        width: 170,
        // The slider does this.
        filterable: false,
        valueGetter: (_, row) => row.metCriteria.length,
        renderCell: ({ row }) => (
          <>
            <strong>
              {row.metCriteria.length} von {total}
            </strong>
            {row.metCriteria.length < total && (
              <Box sx={{ color: 'text.secondary', fontSize: 12 }}>
                fehlt:{' '}
                {missing(row, checkedCriteria)
                  .map(({ name }) => name)
                  .join(', ')}
              </Box>
            )}
          </>
        ),
      },
      ...checkedCriteria.map(criterionColumn),
    ],
    [checkedCriteria, total],
  );

  return (
    <>
      {total > 1 && (
        <Box sx={{ maxWidth: 360, px: 1.25 }}>
          <Box sx={{ ml: -1.25 }}>Erfüllte Kriterien</Box>
          <Slider
            value={[min, max]}
            onChange={(_, value) => setRange(value)}
            min={1}
            max={total}
            step={1}
            marks={Array.from({ length: total }, (_, index) => ({
              value: index + 1,
              label: index + 1,
            }))}
            getAriaLabel={(index) =>
              index === 0
                ? 'Erfüllte Kriterien, mindestens'
                : 'Erfüllte Kriterien, höchstens'
            }
            getAriaValueText={(value) => `${value} von ${total}`}
          />
        </Box>
      )}
      <Box sx={{ display: 'flex', flexDirection: 'column', maxHeight: '85vh' }}>
        <DataGrid
          aria-label="Antworten je Person"
          rows={rows}
          columns={columns}
          initialState={{
            sorting: { sortModel: [{ field: 'met', sort: 'desc' }] },
          }}
          getRowHeight={() => 'auto'}
          columnHeaderHeight={104}
          localeText={{
            ...localeText,
            noRowsLabel: 'Niemand passt zu dieser Auswahl.',
          }}
          showToolbar
          slotProps={{ toolbar: withoutExport }}
          disableColumnSelector
          rowSelection={false}
          sx={{
            '& .MuiDataGrid-cell': {
              py: 1,
              lineHeight: 1.4,
              whiteSpace: 'normal',
            },
            '& .met': { bgcolor: '#edf7ed' },
          }}
        />
      </Box>
    </>
  );
}
