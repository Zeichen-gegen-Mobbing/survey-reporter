import { describe, expect, it } from 'vitest';
import { ChoiceChart, MatrixChart } from './charts';
import { renderSvg } from './renderSvg';

const textsOf = (svg: string) =>
  [
    ...new DOMParser()
      .parseFromString(svg, 'image/svg+xml')
      .querySelectorAll('text'),
  ].map((text) => text.textContent);

describe('charts', () => {
  it('shows the share of every option, also of 0 % and 100 %', () => {
    const [full, percentagesOnly] = renderSvg([
      <ChoiceChart
        width={600}
        options={[
          { label: 'ja', percent: 100, count: 12 },
          { label: 'nein', percent: 0, count: 0 },
        ]}
      />,
      <ChoiceChart
        width={600}
        options={[{ label: 'ja', percent: 63, count: null }]}
      />,
    ]);

    expect(textsOf(full!)).toEqual(
      expect.arrayContaining(['ja', '100 % (12)', 'nein', '0 % (0)']),
    );
    expect(textsOf(percentagesOnly!)).toEqual(
      expect.arrayContaining(['ja', '63 %']),
    );
  });

  it('shows the shares of every row of a matrix', () => {
    const [svg] = renderSvg([
      <MatrixChart
        width={600}
        items={[
          {
            text: 'Zeile 1',
            options: [
              { label: 'oft', percent: 25, count: 3 },
              { label: 'nie', percent: 75, count: 9 },
            ],
          },
        ]}
      />,
    ]);

    expect(textsOf(svg!)).toEqual(
      expect.arrayContaining(['Zeile 1', '25 %', '75 %']),
    );
  });
});
