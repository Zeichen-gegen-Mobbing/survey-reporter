import type { components } from '../api/schema';

export type Participant =
  components['schemas']['BullyingEvaluation']['participants'][number];
export type Criterion = Participant['metCriteria'][number];
type Answers = Participant['answers'];

export const noAnswer = 'keine Antwort';

interface Question {
  text: string;
  /** Tells the questions of a criterion apart. */
  shortText?: string;
  options: string[];
  /** The chosen options, or `undefined` if the question wasn't asked. */
  chosen: (answers: Answers) => string[] | undefined;
}

function singleChoice<K extends keyof Answers>(
  key: K,
  labels: Record<`${NonNullable<Exclude<Answers[K], unknown[]>>}`, string>,
): Pick<Question, 'options' | 'chosen'> {
  return {
    options: Object.values<string>(labels),
    chosen: (answers) => {
      const answer = answers[key];
      return answer === null
        ? []
        : [labels[`${answer}` as keyof typeof labels]];
    },
  };
}

const characteristics: Record<Answers['characteristics'][number], string> = {
  Stronger: 'stärker',
  Older: 'älter',
  MorePopular: 'beliebter',
  Smarter: 'schlauer',
  Other: 'andere',
  None: 'keine davon',
};

const yesOrNo = { true: 'ja', false: 'nein' };

/** The bullying criteria with the questions and options of the survey (issue #11). */
export const criteria: {
  key: Criterion;
  name: string;
  questions: Question[];
}[] = [
  {
    key: 'Frequency',
    name: 'Häufigkeit',
    questions: [
      {
        text: 'Wie oft bist du insgesamt von den Situationen der letzten Frage betroffen?',
        ...singleChoice('frequency', {
          AtLeastOnceAWeek: 'mindestens einmal pro Woche',
          LessThanOnceAWeek: 'weniger als einmal pro Woche',
        }),
      },
    ],
  },
  {
    key: 'Duration',
    name: 'Dauer',
    questions: [
      {
        text: 'Seit wann üben deine Mitschüler:innen diese Handlungen gegen dich aus?',
        ...singleChoice('duration', {
          LessThanOneMonth: 'weniger als einen Monat',
          AtLeastOneMonth: 'mindestens einen Monat',
          AtLeastThreeMonths: 'mindestens drei Monate',
        }),
      },
    ],
  },
  {
    key: 'PowerImbalance',
    name: 'Machtungleichgewicht',
    questions: [
      {
        text: 'Wie viele Schüler:innen üben die Situationen gegen dich aus?',
        shortText: 'Wie viele?',
        ...singleChoice('persons', {
          One: 'eine Person',
          Several: 'mehr als eine Person',
        }),
      },
      {
        text: 'Welche der folgenden Merkmale treffen auf diese eine Person zu?',
        shortText: 'Merkmale?',
        options: Object.values(characteristics),
        chosen: (answers) =>
          answers.persons === 'One' || answers.characteristics.length > 0
            ? answers.characteristics.map((key) => characteristics[key])
            : undefined,
      },
    ],
  },
  {
    key: 'Harm',
    name: 'Verletzung',
    questions: [
      {
        text: 'Wie empfindest du die Situationen, wenn du von ihnen betroffen bist?',
        ...singleChoice('feeling', {
          Hurtful: 'verletzend',
          RatherHurtful: 'eher verletzend',
          Normal: 'normal',
          RatherFun: 'eher spaßig',
          Fun: 'spaßig',
        }),
      },
    ],
  },
  {
    key: 'Helplessness',
    name: 'Hilflosigkeit',
    questions: [
      {
        text: 'Fühlst du dich in den Situationen hilflos?',
        shortText: 'Hilflos?',
        ...singleChoice('feelsHelpless', yesOrNo),
      },
      {
        text: 'Glaubst du, du kannst es allein schaffen, dass deine Mitschüler:innen mit diesen Situationen gegen dich aufhören?',
        shortText: 'Allein beenden?',
        ...singleChoice('canStopItAlone', yesOrNo),
      },
    ],
  },
];
