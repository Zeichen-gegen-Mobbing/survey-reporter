import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { createApiClient } from '../api/client';
import type { components } from '../api/schema';
import { ClassAnswers } from './ClassAnswers';

type Data = components['schemas']['ClassAnswers'];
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

async function renderAnswers(data: Partial<Data> = {}) {
  const answer: Data = {
    finishedResponses: 19,
    situations: 1,
    uncheckedCriteria: [],
    participants: [onlyFrequency, situation, nearMiss],
    ...data,
  };
  render(
    <ClassAnswers
      client={createApiClient('http://localhost/api', () =>
        Promise.resolve(Response.json(answer)),
      )}
      username="user@example.invalid"
      schoolClass={{ school: 'schule-a', grade: '7', class: 'a' }}
      label="Schule: schule-a, Klasse: 7A"
      onBack={vi.fn()}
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

describe('ClassAnswers', () => {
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

  it('warns about missing questions and shows the other criteria', async () => {
    await renderAnswers({
      situations: null,
      uncheckedCriteria: ['Harm'],
      participants: [
        { ...onlyFrequency, metCriteria: ['Frequency', 'Duration'] },
      ],
    });

    expect(screen.getByRole('alert')).toHaveTextContent('Verletzung');
    expect(screen.queryByText(/alle fünf Kriterien$/)).toBeNull();
    expect(metCriteria()).toEqual(['2 von 4']);
    expect(
      screen.queryByRole('columnheader', { name: /^Verletzung/ }),
    ).toBeNull();
  });

  it('speaks only of the other criteria if questions are missing', async () => {
    await renderAnswers({
      situations: null,
      uncheckedCriteria: ['Harm'],
      participants: [],
    });

    expect(
      screen.getByText(
        'In dieser Klasse erfüllt niemand eines der übrigen Kriterien.',
      ),
    ).toBeInTheDocument();
  });

  it('says nothing about the criteria if all questions are missing', async () => {
    await renderAnswers({
      situations: null,
      uncheckedCriteria: [
        'Frequency',
        'Duration',
        'PowerImbalance',
        'Harm',
        'Helplessness',
      ],
      participants: [],
    });

    expect(screen.queryByText(/erfüllt niemand/)).toBeNull();
  });

  it('says if nobody meets a criterion', async () => {
    await renderAnswers({ situations: 0, participants: [] });

    expect(
      screen.getByText('In dieser Klasse erfüllt niemand eines der Kriterien.'),
    ).toBeInTheDocument();
    expect(screen.queryByRole('grid')).toBeNull();
  });
});
