export const mainFont = 'RedHatDisplay';
export const extendedFont = 'RedHatDisplayExtended';
export const emojiFont = 'NotoEmoji';

/** The letters that only the second font file has, e.g. in Turkish and Polish names. */
const extendedLetters =
  /([\u0100-\u0130\u0132-\u0151\u0154-\u02ba\u1e00-\u1eff]+)/;

/** With the characters that combine emoji, e.g. to a family, a skin tone, a flag or a keycap. */
const emoji =
  /((?:[\p{Extended_Pictographic}\p{Regional_Indicator}\p{Emoji_Modifier}\u200d\u{e0020}-\u{e007f}]|\ufe0f|[\d#*]\ufe0f?\u20e3)+)/u;

/** pdfmake doesn't look for a missing letter in another font, so every part of a text names its font. */
export const inFonts = (text: string) => ({
  text: text
    .split(emoji)
    .flatMap((part, index) =>
      index % 2 === 0
        ? part.split(extendedLetters).map((letters, position) => ({
            text: letters,
            font: position % 2 === 0 ? mainFont : extendedFont,
          }))
        : [{ text: part, font: emojiFont }],
    )
    .filter((part) => part.text),
});
