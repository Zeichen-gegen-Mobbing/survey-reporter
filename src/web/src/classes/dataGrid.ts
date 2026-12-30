import { deDE } from '@mui/x-data-grid/locales';

export const { localeText } = deDE.components.MuiDataGrid.defaultProps;

/** Toolbar without CSV export and print: survey data must not be stored (NFR-21). */
export const withoutExport = {
  csvOptions: { disableToolbarButton: true },
  printOptions: { disableToolbarButton: true },
};
