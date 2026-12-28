import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import type { ReactElement } from 'react';
import { BrowserRouter } from 'react-router';
import { describe, expect, it } from 'vitest';
import { createApiClient } from '../api/client';
import type { components } from '../api/schema';
import { BullyingEvaluation } from './BullyingEvaluation';

type Data = components['schemas']['BullyingEvaluation'];
type Participant = Data['participants'][number];

const noAnswers: Participant['answers'] = {
  frequency: null,
  duration: null,
  persons: null,
  characteristics: [],
  feeling: null,
  feelsHelpless: null,
  canStopItAlone: null,
};
const situation: Participant = {
  metCriteria: [
    'Frequency',
    'Duration',
    'PowerImbalance',
    'Harm',
    'Helplessness',
  ],
  answers: {
    frequency: 'AtLeastOnceAWeek',
    duration: 'AtLeastThreeMonths',
    persons: 'One',
    characteristics: ['Older', 'Other'],
    feeling: 'Hurtful',
    feelsHelpless: true,
    canStopItAlone: false,
  },
};
const nearMiss: Participant = {
  metCriteria: ['Frequency', 'PowerImbalance', 'Harm', 'Helplessness'],
  answers: {
    ...situation.answers,
    duration: 'LessThanOneMonth',
    persons: 'Several',
    characteristics: [],
    feeling: 'RatherHurtful',
  },
};
const onlyFrequency: Participant = {
  metCriteria: ['Frequency'],
  answers: { ...noAnswers, frequency: 'AtLeastOnceAWeek', persons: 'One' },
};

const renderInRouter = (element: ReactElement) =>
  render(element, { wrapper: BrowserRouter });

async function renderAnswers(data: Partial<Data> = {}) {
  const answer: Data = {
    finishedResponses: 19,
    situations: 1,
    participants: [onlyFrequency, situation, nearMiss],
    ...data,
  };
  renderInRouter(
    <BullyingEvaluation
      client={createApiClient('http://localhost/api', () =>
        Promise.resolve(Response.json(answer)),
      )}
      username="user@example.invalid"
      schoolClass={{ school: 'schule-a', grade: '7', class: 'a' }}
    />,
  );
  await waitFor(() =>
    expect(screen.queryByText('Antworten werden geladen …')).toBeNull(),
  );
}

const metCriteria = () =>
  screen
    .getAllByRole('gridcell', { name: /^\d von \d/ })
    .map((cell) => cell.textContent.slice(0, 7));
const row = (name: RegExp) =>
  within(
    screen.getByRole('gridcell', { name }).closest<HTMLElement>('[role=row]')!,
  );
const slider = (name: RegExp) => screen.getByRole('slider', { name });

describe('BullyingEvaluation', () => {
  it('asks for a class with empty keys', () => {
    const requests: Request[] = [];
    renderInRouter(
      <BullyingEvaluation
        client={createApiClient('http://localhost/api', (request) => {
          requests.push(request);
          return new Promise(() => {});
        })}
        username="user@example.invalid"
        schoolClass={{ school: 'Schule Ä/B', grade: '', class: '' }}
      />,
    );

    expect(requests[0]!.url).toBe(
      'http://localhost/api/bullying-evaluation?school=Schule%20%C3%84%2FB&grade=&class=',
    );
  });

  it('names a missing school and class as missing', () => {
    renderInRouter(
      <BullyingEvaluation
        client={createApiClient(
          'http://localhost/api',
          () => new Promise(() => {}),
        )}
        username="user@example.invalid"
        schoolClass={{ school: '', grade: '', class: '' }}
      />,
    );

    expect(
      screen.getByRole('heading', { name: 'ohne Angabe ohne Klassenangabe' }),
    ).toBeVisible();
  });

  it('shows how many meet all five criteria', async () => {
    await renderAnswers();

    expect(screen.getByText('1 von 19').closest('p')).toHaveTextContent(
      '1 von 19 erfüllt alle fünf Kriterien',
    );
  });

  it('shows the most met criteria first and what is missing', async () => {
    await renderAnswers();

    expect(metCriteria()).toEqual(['5 von 5', '4 von 5', '1 von 5']);
    expect(row(/^4 von 5/).getByText('fehlt: Dauer')).toBeInTheDocument();
  });

  it('shows the answers and whether they meet the criterion', async () => {
    await renderAnswers();

    const answers = row(/^4 von 5/);
    expect(
      answers.getByRole('gridcell', {
        name: /^nicht erfüllt ?weniger als einen Monat$/,
      }),
    ).toBeInTheDocument();
    expect(
      answers.getByRole('gridcell', { name: /^erfüllt ?eher verletzend$/ }),
    ).toBeInTheDocument();
    expect(
      row(/^5 von 5/).getByRole('gridcell', { name: /älter, andere/ }),
    ).toBeInTheDocument();
  });

  it('tells questions without an answer from questions that were not asked', async () => {
    await renderAnswers();

    expect(
      row(/^1 von 5/).getByRole('gridcell', {
        name: /eine Person\s*Merkmale\?\s*keine Antwort/,
      }),
    ).toBeInTheDocument();
    expect(row(/^4 von 5/).queryByText(/Merkmale\?/)).toBeNull();
  });

  it('filters by the number of met criteria', async () => {
    await renderAnswers();

    fireEvent.change(slider(/mindestens/), { target: { value: 4 } });
    await waitFor(() => expect(metCriteria()).toEqual(['5 von 5', '4 von 5']));

    fireEvent.change(slider(/höchstens/), { target: { value: 4 } });
    await waitFor(() => expect(metCriteria()).toEqual(['4 von 5']));
  });

  it('combines a column filter with the slider', async () => {
    const lessOften: Participant = {
      metCriteria: ['Duration', 'PowerImbalance', 'Harm', 'Helplessness'],
      answers: { ...situation.answers, frequency: 'LessThanOnceAWeek' },
    };
    await renderAnswers({
      participants: [onlyFrequency, situation, lessOften],
    });

    // The panel starts with the first filterable column, "Häufigkeit".
    fireEvent.click(screen.getByRole('button', { name: /Filter/ }));
    const value = await screen.findByPlaceholderText('Wert filtern');
    fireEvent.change(value, { target: { value: 'erfüllt' } });
    fireEvent.click(await screen.findByRole('option', { name: 'erfüllt' }));
    await waitFor(() => expect(metCriteria()).toEqual(['5 von 5', '1 von 5']));

    fireEvent.change(slider(/mindestens/), { target: { value: 4 } });
    await waitFor(() => expect(metCriteria()).toEqual(['5 von 5']));
  });

  it('searches the answers', async () => {
    await renderAnswers();

    fireEvent.click(screen.getByRole('button', { name: 'Suchen' }));
    fireEvent.change(screen.getByRole('searchbox'), {
      target: { value: 'drei Monate' },
    });

    await waitFor(() => expect(metCriteria()).toEqual(['5 von 5']));
  });

  it('says if nobody meets a criterion', async () => {
    await renderAnswers({ situations: 0, participants: [] });

    expect(
      screen.getByText('In dieser Klasse erfüllt niemand eines der Kriterien.'),
    ).toBeInTheDocument();
    expect(screen.queryByRole('grid')).toBeNull();
  });
});
