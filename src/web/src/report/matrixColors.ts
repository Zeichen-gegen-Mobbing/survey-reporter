export const dark = '#212121';
const light = '#ffffff';

/** From the first to the last option of a matrix, with the text color that is readable on it. */
const matrixColors = [
  { color: '#0e3d7e', text: light },
  { color: '#1b64be', text: light },
  { color: '#5aa3f0', text: dark },
  { color: '#9cc8f7', text: dark },
  { color: '#d6e8fc', text: dark },
];
export const matrixColor = (index: number) =>
  matrixColors[index % matrixColors.length]!;
