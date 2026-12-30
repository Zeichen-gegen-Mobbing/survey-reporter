import type { ComponentProps, ReactNode } from 'react';
import { BarChart } from '@mui/x-charts/BarChart';
import { useXScale, useYScale } from '@mui/x-charts/hooks';
import { dark, matrixColor } from './matrixColors';
import type { ReportOption, ReportQuestion } from './reportTypes';

const fontSize = 11;
const smallestFontSize = 7;
const maxHeight = 240;
/** Leaves room for a title of three lines and a legend of two. */
const maxMatrixHeight = 200;
const barColor = '#1b64be';

function wrap(text: string, maxLength: number) {
  return text.split(/\s+/).reduce<string[]>((lines, word) => {
    const line = lines.at(-1);
    return line !== undefined && `${line} ${word}`.length <= maxLength
      ? [...lines.slice(0, -1), `${line} ${word}`]
      : [...lines, word];
  }, []);
}

/** Wraps a label and makes it smaller if it doesn't fit into its row. */
function fitLabel(text: string, width: number, height: number) {
  for (let size = fontSize; ; size--) {
    // Half the font size per character, roughly, because the PDF uses another font than the browser.
    const lines = wrap(text, Math.floor(width / (size * 0.51)));
    const lineHeight = size * 1.18;
    if (lines.length * lineHeight <= height || size === smallestFontSize) {
      return { lines, size, lineHeight };
    }
  }
}

/** The chart's own labels cut off long texts instead of wrapping them. */
function RowLabel({
  x,
  y,
  text,
  width,
  height,
}: {
  x?: string | number;
  y?: string | number;
  text: string;
  width: number;
  height: number;
}) {
  const { lines, size, lineHeight } = fitLabel(text, width, height);
  return (
    <text x={x} y={y} textAnchor="end" style={{ fontSize: size, fill: dark }}>
      {lines.map((line, index) => (
        <tspan
          key={index}
          x={x}
          dy={
            index === 0
              ? size * 0.35 - ((lines.length - 1) * lineHeight) / 2
              : lineHeight
          }
        >
          {line}
        </tspan>
      ))}
    </text>
  );
}

function HorizontalBars({
  labels,
  labelWidth,
  labelSpace = 0,
  width,
  rowHeight,
  series,
  labelSize = () => fontSize,
  heightLimit = maxHeight,
  textColor,
  children,
}: {
  labels: string[];
  labelWidth: number;
  /** To the right of the longest bar. */
  labelSpace?: number;
  width: number;
  rowHeight: number;
  series: ComponentProps<typeof BarChart>['series'];
  labelSize?: (seriesId: string, dataIndex: number) => number;
  heightLimit?: number;
  textColor?: (seriesId: string) => string;
  children?: ReactNode;
}) {
  const height = Math.min(labels.length * rowHeight, heightLimit);
  return (
    <BarChart
      layout="horizontal"
      width={width}
      height={height}
      margin={{ top: 0, bottom: 0, left: 0, right: labelSpace }}
      skipAnimation
      hideLegend
      yAxis={[
        {
          scaleType: 'band',
          // Two options can have the same text, so the axis has their positions.
          data: labels.map((_, index) => String(index)),
          width: labelWidth,
          disableLine: true,
          disableTicks: true,
          tickLabelInterval: () => true,
          categoryGapRatio: 0.3,
        },
      ]}
      xAxis={[{ position: 'none', min: 0, max: 100, domainLimit: 'strict' }]}
      series={series}
      slots={{
        axisTickLabel: (props: {
          x?: string | number;
          y?: string | number;
          text?: string;
        }) => (
          <RowLabel
            x={props.x}
            y={props.y}
            text={labels[Number(props.text)] ?? ''}
            width={labelWidth - 10}
            height={height / labels.length}
          />
        ),
      }}
      slotProps={{
        barLabel: ({ seriesId, dataIndex }) => ({
          style: {
            fontSize: labelSize(String(seriesId), dataIndex),
            fill: textColor?.(String(seriesId)),
          },
        }),
      }}
    >
      {children}
    </BarChart>
  );
}

const shareOf = ({ percent, count }: ReportOption) =>
  count === null ? `${percent} %` : `${percent} % (${count})`;

/** The chart's own bar labels are cut off at 100 % and missing at 0 %. */
function Shares({ options }: { options: ReportOption[] }) {
  const xScale = useXScale<'linear'>();
  const yScale = useYScale<'band'>();
  return options.map((option, index) => (
    <text
      key={index}
      x={xScale(option.percent) + 4}
      y={yScale(String(index))! + yScale.bandwidth() / 2 + fontSize * 0.35}
      style={{ fontSize, fill: dark }}
    >
      {shareOf(option)}
    </text>
  ));
}

/** One bar per option. */
export function ChoiceChart({
  options,
  width,
}: {
  options: ReportOption[];
  width: number;
}) {
  return (
    <HorizontalBars
      labels={options.map(({ label }) => label)}
      labelWidth={width * 0.45}
      labelSpace={60}
      width={width}
      rowHeight={36}
      series={[
        {
          data: options.map(({ percent }) => percent),
          color: barColor,
        },
      ]}
    >
      <Shares options={options} />
    </HorizontalBars>
  );
}

/** One stacked bar per item. */
export function MatrixChart({
  items,
  width,
}: {
  items: ReportQuestion['items'];
  width: number;
}) {
  const labelWidth = width * 0.45;
  const segmentWidth = (percent: number) =>
    ((width - labelWidth) * percent) / 100;
  /** A label is wider than a narrow segment and would cover its neighbours. */
  const label = (percent: number) => {
    if (segmentWidth(percent) >= 24) return `${percent} %`;
    return segmentWidth(percent) >= 10 ? `${percent}%` : null;
  };
  return (
    <HorizontalBars
      labels={items.map(({ text }) => text)}
      labelWidth={labelWidth}
      width={width}
      rowHeight={30}
      heightLimit={maxMatrixHeight}
      labelSize={(seriesId, dataIndex) =>
        segmentWidth(items[dataIndex]!.options[Number(seriesId)]!.percent) >= 24
          ? fontSize
          : smallestFontSize
      }
      textColor={(seriesId) => matrixColor(Number(seriesId)).text}
      series={(items[0]?.options ?? []).map((_, index) => ({
        id: String(index),
        stack: 'item',
        color: matrixColor(index).color,
        data: items.map(({ options }) => options[index]!.percent),
        barLabel: ({ value }) => label(value ?? 0),
      }))}
    />
  );
}
