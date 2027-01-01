import emoji from '@fontsource/noto-emoji/files/noto-emoji-emoji-400-normal.woff?url';
import latin from '@fontsource/red-hat-display/files/red-hat-display-latin-400-normal.woff?url';
import latinBold from '@fontsource/red-hat-display/files/red-hat-display-latin-700-normal.woff?url';
import latinExtended from '@fontsource/red-hat-display/files/red-hat-display-latin-ext-400-normal.woff?url';
import latinExtendedBold from '@fontsource/red-hat-display/files/red-hat-display-latin-ext-700-normal.woff?url';
import { emojiFont, extendedFont, mainFont } from './fontNames';

// pdfmake fetches only absolute URLs.
const absolute = (path: string) => new URL(path, window.location.href).href;

/** The app serves the files itself. WOFF, because pdfmake fails to embed the WOFF2 files. */
export const pdfFonts = {
  [mainFont]: { normal: absolute(latin), bold: absolute(latinBold) },
  [extendedFont]: {
    normal: absolute(latinExtended),
    bold: absolute(latinExtendedBold),
  },
  [emojiFont]: { normal: absolute(emoji), bold: absolute(emoji) },
};
