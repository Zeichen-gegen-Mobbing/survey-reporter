// Fake LamaPoll API for development and tests only, never deployed.
// It stands in for https://app.lamapoll.de/api/v2, so local runs, API tests (Bruno) and end-to-end tests
// (Playwright) need no API key and no real survey data. The API reads its address from LamaPoll__BaseUrl
// (see src/SurveyReporter.Api/local.settings.sample.json).
//
// - Listens on 127.0.0.1 only and accepts any bearer token.
// - Covers only the endpoints and parameters the app uses. Their format follows LamaPoll's documentation
//   (https://app.lamapoll.de/api/v2/index.html). The columns vFINISHED and vATTR1 to vATTR3 with their meaning
//   come from the maintainer's evaluation script, those of the bullying questions from issue #11. The structure of
//   the question catalog (types, variables, codes) was checked by the maintainer on 2026-12-30, the shapes of texts,
//   labels and items on 2027-01-01. The texts themselves are synthetic.
// - Like the real API, it ignores the documented parameter "variables" (checked by the maintainer on 2026-12-24).
//   It returns a small synthetic selection of columns and questions; the real survey has many more.
// - All schools, classes and responses are synthetic. Never add real survey data.
import { createServer } from 'node:http';

const survey = { id: 1, name: 'local-survey' };

/** `finished` finished and `unfinished` unfinished responses of one class. */
const classes = [
  { school: 'schule-a', grade: '7', class: 'a', finished: 24, unfinished: 2 },
  { school: 'schule-a', grade: '7', class: 'b', finished: 21, unfinished: 0 },
  { school: 'schule-a', grade: '10', class: 'a', finished: 19, unfinished: 1 },
  { school: 'schule-b', grade: '8', class: '', finished: 12, unfinished: 0 },
  // Few enough that the report has only percentages.
  { school: 'schule-b', grade: '8', class: 'b', finished: 7, unfinished: 0 },
  { school: 'schule-b', grade: '9', class: 'c', finished: 0, unfinished: 3 },
  { school: '', grade: '', class: '', finished: 0, unfinished: 1 },
  // A slash in a value, which has to survive the query string.
  { school: 'schule-b', grade: '5/6', class: 'a', finished: 3, unfinished: 0 },
];

/**
 * Synthetic free text with everything that CSV has to quote. The line break is a deliberate harder case: LamaPoll
 * documents that it joins the lines by default (useMultiline=false).
 */
const freeText = 'Synthetischer Freitext; mit "Anführungszeichen"\nund Zeilenumbruch';

const bullyingColumns = ['V14', 'V15', 'V197', 'V17', 'V18', 'V19', 'V20', 'V21', 'V42', 'V93', 'V198', 'V102'];
/** Synthetic answers to the bullying questions (codes in issue #11), repeated within each class. A question without an answer is empty. */
const bullyingAnswers = [
  // All five criteria: several persons, or one person who is older.
  ['1', '3', '2', '', '', '', '', '', '', '1', '1', '2'],
  ['1', '2', '1', '', '1', '1', '', '', '', '2', '2', '2'],
  // All but the power imbalance.
  ['1', '3', '1', '', '', '', '', '', '1', '1', '1', '1'],
  // All but the duration.
  ['1', '1', '2', '', '', '', '', '', '', '2', '1', ''],
  // Duration and helplessness.
  ['2', '2', '1', '', '', '', '', '', '1', '3', '2', '2'],
  // Only the frequency.
  ['1', '', '1', '', '', '', '', '', '', '4', '2', '1'],
  // None.
  ['2', '1', '1', '', '', '', '', '', '1', '5', '2', '1'],
  bullyingColumns.map(() => ''),
];

const texts = (values) => values.map((de) => ({ de }));
/** Only the rows of a matrix have a name; LamaPoll sends an empty array for the others. */
const unnamedItems = [{ id: '1', name: [] }];
const choice = (question, variable, labels) => ({
  type: 'CHOICE',
  question,
  groups: [{ varnames: [variable], codes: labels.map((_, index) => String(index + 1)), labels: texts(labels), items: unnamedItems }],
});
/** `options` maps the variables to their labels. The last one can have a text of its own. */
const multipleChoice = (question, options, ownText) => ({
  type: 'CHOICE',
  question,
  groups: [
    {
      varnames: Object.keys(options),
      codes: Object.keys(options).map(() => '1'),
      labels: texts(Object.values(options)),
      items: unnamedItems,
    },
    ...(ownText ? [{ inputType: 'SINGLELINE', varnames: [ownText], codes: ['1'], labels: [], items: unnamedItems }] : []),
  ],
});
const matrixItems = [
  'Jemand wird ausgelacht.',
  'Jemand wird beleidigt.',
  'Jemand wird absichtlich ausgeschlossen, zum Beispiel in der Pause oder bei Gruppenarbeiten.',
  'Jemandem werden Sachen weggenommen oder kaputt gemacht.',
  'Über jemanden werden Gerüchte verbreitet.',
  'Jemand wird geschubst oder geschlagen.',
  'Jemand wird bedroht.',
  'Über jemanden wird in Chats schlecht geredet.',
  'Von jemandem werden peinliche Bilder verschickt.',
];
const matrixColumns = matrixItems.map((_, index) => `V5.C${index + 3}`);
const yesNo = ['ja', 'nein'];

/** Synthetic questions, two per page. */
const questions = [
  choice('Hast du den Text gelesen?', 'V1', ['ja', 'teilweise', 'nein']),
  {
    type: 'MATRIX',
    question: 'Wie oft passiert das in deiner Klasse?',
    groups: [
      {
        varnames: matrixColumns,
        codes: ['1', '2', '3', '4', '5'],
        labels: texts(['jeden Tag', 'jede Woche', 'jeden Monat', 'seltener', 'nie']),
        items: matrixItems.map((de, index) => ({ id: String(index + 1), name: { de } })),
      },
    ],
  },
  choice('Wie oft bist du betroffen?', 'V14', ['mindestens einmal pro Woche', 'weniger als einmal pro Woche']),
  choice('Seit wann?', 'V15', ['weniger als einen Monat', 'mindestens einen Monat', 'mindestens drei Monate']),
  choice('Wie viele Personen machen das?', 'V197', ['eine Person', 'mehrere Personen']),
  multipleChoice('Was trifft auf diese Person zu?', {
    V17: 'Die Person ist stärker als ich.',
    V18: 'Die Person ist älter als ich.',
    V19: 'Die Person ist beliebter als ich und hat dabei besonders viele Freundinnen und Freunde.',
    V20: 'Die Person ist klüger als ich.',
    V21: 'Die Person ist mir anders überlegen.',
    V42: 'Keine dieser Aussagen trifft zu.',
  }),
  choice('Wie fühlt sich das an?', 'V93', ['verletzend', 'eher verletzend', 'normal', 'eher lustig', 'lustig']),
  choice('Fühlst du dich hilflos?', 'V198', yesNo),
  choice('Kannst du es allein beenden?', 'V102', yesNo),
  multipleChoice('An wen würdest du dich wenden?', { V38: 'Eltern', V39: 'Lehrkraft', V40: 'andere:' }, 'V40.1'),
  choice('Hast du schon einmal mit jemandem darüber gesprochen?', 'V60', yesNo),
  { type: 'INPUT', question: 'Was möchtest du noch sagen?', groups: [{ inputType: 'MULTILINE', varnames: ['V57'], codes: [''], labels: [], items: unnamedItems }] },
].map(({ type, question, groups }, index) => ({
  id: index + 1,
  pollId: survey.id,
  pagePosition: Math.floor(index / 2) + 1,
  position: (index % 2) + 1,
  type,
  question: { de: question },
  groups,
}));

const responses = classes
  .flatMap(({ school, grade, class: name, finished, unfinished }) =>
    Array.from({ length: finished + unfinished }, (_, index) => ({
      school,
      grade,
      name,
      isFinished: index < finished,
      bullying: bullyingAnswers[index % bullyingAnswers.length],
      index,
    })),
  )
  .map(({ school, grade, name, isFinished, bullying, index }, row) => ({
    vID: String(row + 1),
    vCOMPLETED: isFinished ? '1' : '0',
    vFINISHED: isFinished ? '1' : '0',
    vATTR1: school,
    vATTR2: grade,
    vATTR3: name,
    vATTR4: '',
    vDATE: '2026-01-01',
    V1: String((index % 3) + 1),
    ...Object.fromEntries(bullyingColumns.map((column, position) => [column, bullying[position]])),
    ...Object.fromEntries(matrixColumns.map((column, position) => [column, String(((index + position * position) % 5) + 1)])),
    V38: index % 2 === 0 ? '1' : '',
    V39: index % 3 === 0 ? '1' : '',
    V40: index % 6 === 5 ? '1' : '',
    'V40.1': index % 6 === 5 ? 'Synthetische Vertrauensperson' : '',
    // Too few answers per class for the report.
    V60: index < 3 ? '1' : '',
    V57: index % 4 === 0 ? freeText : '',
  }));

/** All columns of all responses, all values quoted. */
function csv(delimiter) {
  const line = (values) => `${values.map((value) => `"${value.replaceAll('"', '""')}"`).join(delimiter)}\n`;
  return [Object.keys(responses[0]), ...responses.map(Object.values)].map(line).join('');
}

function answer(request) {
  const url = new URL(request.url ?? '/', 'http://127.0.0.1');
  if (!/^Bearer \S/.test(request.headers.authorization ?? '')) {
    return [401, { message: 'Unauthorized' }];
  }
  if (request.method === 'GET' && url.pathname === '/api/v2/polls') {
    return [200, survey.name.includes(url.searchParams.get('search') ?? '') ? [survey] : []];
  }
  if (request.method === 'GET' && url.pathname === `/api/v2/polls/${survey.id}/questions`) {
    // Unsorted and only 25 by default, like the real API.
    return [200, questions.toReversed().slice(0, Number(url.searchParams.get('limit') ?? 25))];
  }
  if (request.method === 'GET' && url.pathname === `/api/v2/polls/${survey.id}/legacyResults`) {
    return [200, { success: true, code: 200, data: csv(url.searchParams.get('delimiter') ?? ',') }];
  }
  return [404, { message: 'Not Found' }];
}

const port = 7073;
createServer((request, response) => {
  const [status, body] = answer(request);
  response.writeHead(status, {
    'Cache-Control': 'no-store',
    'Content-Type': 'application/json; charset=utf-8',
    'X-Content-Type-Options': 'nosniff',
  });
  response.end(JSON.stringify(body));
}).listen(port, '127.0.0.1', () => {
  console.log(`Fake LamaPoll (local tests only) on http://127.0.0.1:${port}/api/v2`);
});
