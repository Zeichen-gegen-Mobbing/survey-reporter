export const mainFont = 'RedHatDisplay';
export const extendedFont = 'RedHatDisplayExtended';

/** The letters that only the second font file has, e.g. in Turkish and Polish names. */
const extendedLetters =
  /([\u0100-\u0130\u0132-\u0151\u0154-\u02ba\u1e00-\u1eff]+)/;

/** pdfmake doesn't look for a missing letter in another font, so every part of a text names its font. */
export const inFonts = (text: string) => ({
  text: text
    .split(extendedLetters)
    .map((part, index) => ({
      text: part,
      font: index % 2 === 0 ? mainFont : extendedFont,
    }))
    .filter((part) => part.text),
});
