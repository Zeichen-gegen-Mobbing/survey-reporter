import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { BrowserRouter } from 'react-router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { classResult, limits } from '../test/classResult';
import { downloadReport } from './downloadReport';
import { ReportButton } from './ReportButton';
import type { ReportedClass } from './reportTypes';

vi.mock('./downloadReport', () => ({
  downloadReport: vi.fn(() => Promise.resolve()),
}));

function renderButton(
  anonymityLevel: ReportedClass['report']['anonymityLevel'],
) {
  const result = classResult({
    report: { anonymityLevel, limits, hiddenQuestions: 0, questions: [] },
  });
  render(<ReportButton result={result} />, { wrapper: BrowserRouter });
  return result;
}

const downloadButton = () =>
  screen.getByRole('button', { name: 'Bericht herunterladen' });

describe('ReportButton', () => {
  beforeEach(() => {
    vi.mocked(downloadReport).mockClear();
    window.history.replaceState(null, '', '/class');
  });

  it('offers no report for too few responses', () => {
    renderButton('NoReport');

    expect(downloadButton()).toBeDisabled();
    expect(screen.getByRole('status')).toHaveTextContent('Erst ab 6');
  });

  it('downloads a report without free text directly', async () => {
    const result = renderButton('PercentagesOnly');

    fireEvent.click(downloadButton());

    await waitFor(() =>
      expect(screen.getByRole('status')).toHaveTextContent(
        'Umfrageergebnisse (schule-a, 7a).pdf wurde heruntergeladen.',
      ),
    );
    expect(downloadReport).toHaveBeenCalledExactlyOnceWith(result);
  });

  it('links to the review of the free text', () => {
    renderButton('Everything');

    expect(
      screen.getByRole('link', { name: 'Bericht erstellen' }),
    ).toHaveAttribute('href', '/report?school=schule-a&grade=7&class=a');
  });

  it('says if the PDF cannot be created', async () => {
    vi.mocked(downloadReport).mockRejectedValueOnce(new Error('test'));
    renderButton('PercentagesOnly');

    fireEvent.click(downloadButton());

    await waitFor(() =>
      expect(screen.getByRole('status')).toHaveTextContent(
        'Der Bericht konnte nicht erstellt werden.',
      ),
    );
  });
});
