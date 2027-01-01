import type { ReactElement } from 'react';
import { flushSync } from 'react-dom';
import { createRoot } from 'react-dom/client';
import { mainFont } from './fontNames';

/**
 * Renders charts outside the visible page and returns their SVG for pdfmake. pdfmake reads no style sheets, so the
 * text styles become attributes.
 */
export function renderSvg(charts: ReactElement[]): string[] {
  const host = document.createElement('div');
  host.style.cssText = 'position:fixed;left:-10000px;top:0';
  host.setAttribute('aria-hidden', 'true');
  document.body.append(host);
  const containers = charts.map(() =>
    host.appendChild(document.createElement('div')),
  );
  const roots = containers.map((container) => createRoot(container));
  try {
    flushSync(() => roots.forEach((root, index) => root.render(charts[index])));
    return containers.map((container) =>
      toStandaloneSvg(container.querySelector('svg')!),
    );
  } finally {
    roots.forEach((root) => root.unmount());
    host.remove();
  }
}

function toStandaloneSvg(svg: SVGSVGElement) {
  const copy = svg.cloneNode(true) as SVGSVGElement;
  const texts = copy.querySelectorAll('text');
  svg.querySelectorAll('text').forEach((text, index) => {
    const style = getComputedStyle(text);
    const target = texts[index]!;
    target.removeAttribute('style');
    target.setAttribute('font-family', mainFont);
    target.setAttribute('font-size', String(parseFloat(style.fontSize)));
    target.setAttribute('fill', style.fill);
    target.setAttribute('text-anchor', style.textAnchor);
    target.setAttribute('dominant-baseline', style.dominantBaseline);
  });
  return new XMLSerializer().serializeToString(copy);
}
