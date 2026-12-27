import { DataGrid, type GridColDef } from '@mui/x-data-grid';
import { deDE } from '@mui/x-data-grid/locales';
import { useMemo, useState } from 'react';
import type { components } from '../api/schema';
import { BullyingSummary } from './BullyingSummary';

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

/** All classes as a table. The selected class is only in memory: in the URL it would end up in the browser history. */
export function ClassSelection({ classes }: { classes: ClassResponses[] }) {
  const [selected, setSelected] = useState<ClassResponses>();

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
      <h2 id="selected-class">Ausgewählte Klasse</h2>
      <p role="status" aria-labelledby="selected-class">
        {selected
          ? `Schule: ${orMissing(selected.school)}, Klasse: ${classLabel(selected, classes)}, beendete Antworten: ${selected.finishedResponses}`
          : 'Klicke in der Tabelle auf eine Klasse oder drücke dort Umschalt+Leertaste.'}
      </p>
      {/* Outside the status, so that screen readers don't read the whole summary on every selection. */}
      {selected && (
        <BullyingSummary
          count={selected.bullying}
          finishedResponses={selected.finishedResponses}
        />
      )}
      <div style={{ display: 'flex', flexDirection: 'column' }}>
        <DataGrid
          aria-label="Beendete Antworten je Klasse"
          rows={classes}
          columns={columns}
          getRowId={rowId}
          localeText={deDE.components.MuiDataGrid.defaultProps.localeText}
          showToolbar
          slotProps={{
            toolbar: {
              csvOptions: { disableToolbarButton: true },
              printOptions: { disableToolbarButton: true },
            },
          }}
          disableColumnSelector
          disableMultipleRowSelection
          keepNonExistentRowsSelected
          onRowSelectionModelChange={({ ids }) =>
            setSelected(classes.find((row) => ids.has(rowId(row))))
          }
        />
      </div>
    </>
  );
}
