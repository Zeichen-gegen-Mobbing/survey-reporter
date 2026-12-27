import { DataGrid, useGridApiRef, type GridColDef } from '@mui/x-data-grid';
import { useEffect, useMemo, useRef } from 'react';
import type { components } from '../api/schema';
import { localeText, withoutExport } from './dataGrid';

export type ClassResponses = components['schemas']['ClassResponses'];

const orMissing = (value: string) => value || 'ohne Angabe';

const shortLabel = (row: ClassResponses) =>
  `${row.grade}${row.class}`.toUpperCase() || 'ohne Klassenangabe';

/** Different classes can have the same short label, e.g. grade 1 with class 1A and grade 11 with class A. */
function classLabel(row: ClassResponses, classes: ClassResponses[]) {
  const label = shortLabel(row);
  const isUnique = !classes.some(
    (other) =>
      other !== row &&
      other.school.toLowerCase() === row.school.toLowerCase() &&
      shortLabel(other) === label,
  );
  return isUnique
    ? label
    : `${label} (Klassenstufe: ${orMissing(row.grade)}, Klasse: ${orMissing(row.class)})`;
}

const rowId = (row: ClassResponses) =>
  JSON.stringify([row.school, row.grade, row.class]);

// Sorts 5A before 10A.
const { compare } = new Intl.Collator('de', { numeric: true });

/** All classes as a table. */
export function ClassSelection({
  classes,
  hidden = false,
  onOpen,
}: {
  classes: ClassResponses[];
  /** Hides the table, but keeps its filter, sorting and scroll position. */
  hidden?: boolean;
  onOpen: (row: ClassResponses, label: string) => void;
}) {
  const grid = useGridApiRef();
  const lastOpened = useRef<ClassResponses>(undefined);

  const open = (row: ClassResponses) => {
    lastOpened.current = row;
    onOpen(
      row,
      `Schule: ${orMissing(row.school)}, Klasse: ${classLabel(row, classes)}`,
    );
  };

  useEffect(() => {
    if (!hidden && lastOpened.current) {
      grid.current?.setCellFocus(rowId(lastOpened.current), 'class');
    }
  }, [grid, hidden]);

  const columns = useMemo<GridColDef<ClassResponses>[]>(
    () => [
      {
        field: 'school',
        headerName: 'Schule',
        flex: 1,
        valueGetter: (_, row) => orMissing(row.school),
      },
      {
        field: 'class',
        headerName: 'Klasse',
        flex: 1,
        valueGetter: (_, row) => classLabel(row, classes),
        sortComparator: compare,
      },
      {
        field: 'finishedResponses',
        headerName: 'Beendete Antworten',
        type: 'number',
        flex: 1,
      },
    ],
    [classes],
  );

  return (
    <div hidden={hidden}>
      <h2>Klassen</h2>
      <p>
        Klicke auf eine Klasse oder drücke in der Tabelle die Eingabetaste, um
        die Antworten der Klasse zu sehen.
      </p>
      <div style={{ display: 'flex', flexDirection: 'column' }}>
        <DataGrid
          apiRef={grid}
          aria-label="Beendete Antworten je Klasse"
          rows={classes}
          columns={columns}
          getRowId={rowId}
          localeText={localeText}
          showToolbar
          slotProps={{ toolbar: withoutExport }}
          disableColumnSelector
          rowSelection={false}
          onRowClick={({ row }) => open(row)}
          onCellKeyDown={({ row }, { key }) => {
            if (key === 'Enter') {
              open(row);
            }
          }}
          sx={{ '& .MuiDataGrid-row': { cursor: 'pointer' } }}
        />
      </div>
    </div>
  );
}
