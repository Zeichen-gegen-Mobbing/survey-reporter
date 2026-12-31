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
import { classResults } from '../test/classResults';
import { BullyingEvaluation } from './BullyingEvaluation';
import type { Participant } from './bullyingQuestions';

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

function renderAnswers(
  participants = [onlyFrequency, situation, nearMiss],
  situations = 1,
) {
  const results = classResults({
    finishedResponses: 19,
    bullying: { situations, participants },
  });
  renderInRouter(
    <BullyingEvaluation schoolClass={results} results={results} />,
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
  it('names a missing school and class as missing', () => {
    renderInRouter(
      <BullyingEvaluation
        schoolClass={{ school: '', grade: '', class: '' }}
        results={undefined}
      />,
    );

    expect(
      screen.getByRole('heading', { name: 'ohne Angabe ohne Klassenangabe' }),
    ).toBeVisible();
  });

  it('shows how many meet all five criteria', async () => {
    renderAnswers();

    expect(screen.getByText('1 von 19').closest('p')).toHaveTextContent(
      '1 von 19 erfüllt alle fünf Kriterien',
    );
  });

  it('shows the most met criteria first and what is missing', async () => {
    renderAnswers();

    expect(metCriteria()).toEqual(['5 von 5', '4 von 5', '1 von 5']);
    expect(row(/^4 von 5/).getByText('fehlt: Dauer')).toBeInTheDocument();
  });

  it('shows the answers and whether they meet the criterion', async () => {
    renderAnswers();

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
    renderAnswers();

    expect(
      row(/^1 von 5/).getByRole('gridcell', {
        name: /eine Person\s*Merkmale\?\s*keine Antwort/,
      }),
    ).toBeInTheDocument();
    expect(row(/^4 von 5/).queryByText(/Merkmale\?/)).toBeNull();
  });

  it('filters by the number of met criteria', async () => {
    renderAnswers();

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
    renderAnswers([onlyFrequency, situation, lessOften]);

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
    renderAnswers();

    fireEvent.click(screen.getByRole('button', { name: 'Suchen' }));
    fireEvent.change(screen.getByRole('searchbox'), {
      target: { value: 'drei Monate' },
    });

    await waitFor(() => expect(metCriteria()).toEqual(['5 von 5']));
  });

  it('says if nobody meets a criterion', async () => {
    renderAnswers([], 0);

    expect(
      screen.getByText('In dieser Klasse erfüllt niemand eines der Kriterien.'),
    ).toBeInTheDocument();
    expect(screen.queryByRole('grid')).toBeNull();
  });
});
