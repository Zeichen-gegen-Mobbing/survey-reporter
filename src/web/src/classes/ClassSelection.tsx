import { DataGrid, useGridApiRef, type GridColDef } from '@mui/x-data-grid';
import { useEffect, useMemo, useRef } from 'react';
import type { components } from '../api/schema';
import { classLabel, orMissing } from './classLabel';
import { localeText, withoutExport } from './dataGrid';
import { useTableQuery } from './useTableQuery';

type ClassResponses = components['schemas']['ClassResponses'];

const rowId = (row: ClassResponses) =>
  JSON.stringify([row.school, row.grade, row.class]);

// Sorts 5A before 10A.
const { compare } = new Intl.Collator('de', { numeric: true });

/** All classes as a table. */
export function ClassSelection({
  classes,
  opened,
  onOpen,
}: {
  classes: ClassResponses[];
  /** Hides the table while this class is open, but keeps its filter and sorting. */
  opened?: ClassResponses;
  onOpen: (row: ClassResponses) => void;
}) {
  const grid = useGridApiRef();
  const tableQuery = useTableQuery();
  const lastOpened = useRef<ClassResponses>(undefined);

  useEffect(() => {
    if (opened) {
      lastOpened.current = opened;
    } else if (lastOpened.current) {
      grid.current?.setCellFocus(rowId(lastOpened.current), 'class');
    }
  }, [grid, opened]);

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
    <div hidden={opened !== undefined}>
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
          slotProps={{ toolbar: withoutExport }}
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
    </div>
  );
}
