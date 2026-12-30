import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { BrowserRouter } from 'react-router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createApiClient } from '../api/client';
import { downloadReport } from './downloadReport';
import { ReportButton } from './ReportButton';
import type { ClassReport } from './reportTypes';

vi.mock('./downloadReport', () => ({
  downloadReport: vi.fn(() => Promise.resolve()),
  loadPdfCreation: () => Promise.resolve(),
}));

const schoolClass = { school: 'schule-a', grade: '7', class: 'a' };
const report: ClassReport = {
  finishedResponses: 7,
  content: 'PercentagesOnly',
  hiddenQuestions: 0,
  questions: [],
};

function renderButton(
  finishedResponses: number,
  answer: () => Response = () => Response.json(report),
) {
  const requests: Request[] = [];
  render(
    <ReportButton
      finishedResponses={finishedResponses}
      client={createApiClient('http://localhost/api', (request) => {
        requests.push(request);
        return Promise.resolve(answer());
      })}
      username="user@example.invalid"
      schoolClass={schoolClass}
    />,
    { wrapper: BrowserRouter },
  );
  return requests;
}

const downloadButton = () =>
  screen.getByRole('button', { name: 'Bericht herunterladen' });

describe('ReportButton', () => {
  beforeEach(() => {
    vi.mocked(downloadReport).mockClear();
    window.history.replaceState(null, '', '/class');
  });

  it('offers no report for fewer than 5 responses', () => {
    renderButton(4);

    expect(downloadButton()).toBeDisabled();
    expect(screen.getByRole('status')).toHaveTextContent('Erst ab 5');
  });

  it.each([5, 9])('downloads the report of %i responses', async (responses) => {
    const requests = renderButton(responses);
    expect(requests).toHaveLength(0);

    fireEvent.click(downloadButton());

    await waitFor(() =>
      expect(downloadReport).toHaveBeenCalledWith(report, schoolClass),
    );
    expect(requests[0]!.url).toBe(
      'http://localhost/api/report?school=schule-a&grade=7&class=a',
    );
    await waitFor(() =>
      expect(screen.getByRole('status')).toHaveTextContent(
        'Umfrageergebnisse (schule-a, 7a).pdf wurde heruntergeladen.',
      ),
    );
  });

  it('opens the review instead of downloading free text that nobody has reviewed', async () => {
    renderButton(9, () => Response.json({ ...report, content: 'Full' }));

    fireEvent.click(downloadButton());

    await waitFor(() => expect(window.location.pathname).toBe('/report'));
    expect(downloadReport).not.toHaveBeenCalled();
  });

  it('links to the review from 10 responses on', () => {
    renderButton(10);

    expect(
      screen.getByRole('link', { name: 'Bericht erstellen' }),
    ).toHaveAttribute('href', '/report?school=schule-a&grade=7&class=a');
  });

  it('says why the answers cannot be loaded', async () => {
    renderButton(7, () =>
      Response.json({ error: 'Unavailable' }, { status: 500 }),
    );

    fireEvent.click(downloadButton());

    await waitFor(() =>
      expect(screen.getByRole('status')).toHaveTextContent(
        'LamaPoll ist gerade nicht erreichbar.',
      ),
    );
    expect(downloadButton()).toBeEnabled();
  });

  it('says if the PDF cannot be created', async () => {
    vi.mocked(downloadReport).mockRejectedValueOnce(new Error('test'));
    renderButton(7);

    fireEvent.click(downloadButton());

    await waitFor(() =>
      expect(screen.getByRole('status')).toHaveTextContent(
        'Der Bericht konnte nicht erstellt werden.',
      ),
    );
  });
});
