import { createTheme } from '@mui/material/styles';

/** The main colour of Zeichen gegen Mobbing. Orange (#FCA106) is the only other colour to add if one is needed. */
export const theme = createTheme({
  palette: {
    primary: { main: '#1037a6' },
    background: { default: '#f5f5f5' },
  },
  shape: { borderRadius: 8 },
  typography: {
    fontFamily: '"Red Hat Display", system-ui, sans-serif',
    button: { textTransform: 'none', fontWeight: 700 },
  },
  motion: { reducedMotion: 'system' },
});
