import { DataGrid, useGridApiRef, type GridColDef } from '@mui/x-data-grid';
import { useEffect, useMemo } from 'react';
import type { components } from '../api/schema';
import { classLabel, orMissing } from './classLabel';
import { isSameClass, type SchoolClass } from './classPath';
import { ClassToolbar } from './ClassToolbar';
import { localeText } from './dataGrid';
import { useTableQuery } from './useTableQuery';

type ClassResponses = components['schemas']['ClassResponses'];

const rowId = (row: SchoolClass) =>
  JSON.stringify([row.school, row.grade, row.class]);

// Sorts 5A before 10A.
const { compare } = new Intl.Collator('de', { numeric: true });

/** All classes as a table. */
export function ClassSelection({
  classes,
  lastOpened,
  onOpen,
}: {
  classes: ClassResponses[];
  /** Gets the focus. */
  lastOpened?: SchoolClass;
  onOpen: (row: ClassResponses) => void;
}) {
  const grid = useGridApiRef();
  const tableQuery = useTableQuery();

  useEffect(() => {
    const row =
      lastOpened && classes.find((other) => isSameClass(other, lastOpened));
    if (row) {
      grid.current?.setCellFocus(rowId(row), 'class');
    }
  }, [grid, classes, lastOpened]);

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
    <>
      <h2>Klassen</h2>
      <p>
        Klicke auf eine Klasse oder drücke in der Tabelle die Eingabetaste, um
        die Antworten der Klasse zu sehen.
      </p>
      <div style={{ display: 'flex', flexDirection: 'column' }}>
        <DataGrid
          {...tableQuery}
          apiRef={grid}
          aria-label="Beendete Antworten je Klasse"
          rows={classes}
          columns={columns}
          getRowId={rowId}
          localeText={localeText}
          showToolbar
          slots={{ toolbar: ClassToolbar }}
          disableColumnSelector
          rowSelection={false}
          onRowClick={({ row }) => onOpen(row)}
          onCellKeyDown={({ row }, { key }) => {
            if (key === 'Enter') {
              onOpen(row);
            }
          }}
          sx={{ '& .MuiDataGrid-row': { cursor: 'pointer' } }}
        />
      </div>
    </>
  );
}
