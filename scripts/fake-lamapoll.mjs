// Fake LamaPoll API for development and tests only, never deployed.
// It stands in for https://app.lamapoll.de/api/v2, so local runs, API tests (Bruno) and end-to-end tests
// (Playwright) need no API key and no real survey data. The API reads its address from LamaPoll__BaseUrl
// (see src/SurveyReporter.Api/local.settings.sample.json).
//
// - Listens on 127.0.0.1 only and accepts any bearer token.
// - Covers only the endpoints and parameters the app uses. Their format follows LamaPoll's documentation
//   (https://app.lamapoll.de/api/v2/index.html). The columns vFINISHED and vATTR1 to vATTR3 with their meaning
//   come from the maintainer's evaluation script, those of the bullying questions from #11.
// - Like the real API, it ignores the documented parameter "variables" (checked by the maintainer on 2026-12-24).
//   It returns a small synthetic selection of columns; the real export has many more.
// - All schools, classes and responses are synthetic. Never add real survey data.
import { createServer } from 'node:http';

const survey = { id: 1, name: 'local-survey' };

/** `finished` finished and `unfinished` unfinished responses of one class. */
const classes = [
  { school: 'schule-a', grade: '7', class: 'a', finished: 24, unfinished: 2 },
  { school: 'schule-a', grade: '7', class: 'b', finished: 21, unfinished: 0 },
  { school: 'schule-a', grade: '10', class: 'a', finished: 19, unfinished: 1 },
  { school: 'schule-b', grade: '8', class: '', finished: 12, unfinished: 0 },
  { school: 'schule-b', grade: '9', class: 'c', finished: 0, unfinished: 3 },
  // Too few finished responses for a bullying count.
  { school: 'schule-b', grade: '9', class: 'd', finished: 3, unfinished: 0 },
];

/**
 * Synthetic free text with everything that CSV has to quote. The line break is a deliberate harder case: LamaPoll
 * documents that it joins the lines by default (useMultiline=false).
 */
const freeText = 'Synthetischer Freitext; mit "Anführungszeichen"\nund Zeilenumbruch';

/** The columns of the bullying questions (#11), in the order of the real export. */
const bullyingColumns = ['V14', 'V15', 'V197', 'V17', 'V18', 'V19', 'V20', 'V21', 'V42', 'V93', 'V198', 'V102'];
/**
 * Synthetic answer codes, repeated within each class. LamaPoll documents -1 and -2 as usual codes for "not answered"
 * and "not seen"; which value it uses for skipped questions isn't verified, so all of them and an empty one appear.
 */
const bullyingAnswers = [
  // All five criteria: several persons, or one person who is older.
  ['1', '3', '2', '-2', '-2', '-2', '-2', '-2', '-2', '1', '1', '2'],
  ['1', '2', '1', '0', '1', '0', '0', '0', '0', '2', '2', '2'],
  // Four criteria: one person with none of the characteristics.
  ['1', '3', '1', '0', '0', '0', '0', '0', '1', '1', '1', '1'],
  // Only the frequency.
  ['1', '1', '1', '0', '0', '0', '0', '0', '1', '4', '2', '1'],
  // Affected, but no criterion.
  ['2', '1', '1', '0', '0', '0', '0', '0', '1', '5', '2', '1'],
  // Not affected: all questions skipped.
  Array(12).fill('-2'),
  Array(12).fill('-1'),
  Array(12).fill(''),
];

const responses = classes
  .flatMap(({ school, grade, class: name, finished, unfinished }) =>
    Array.from({ length: finished + unfinished }, (_, index) => ({
      school,
      grade,
      name,
      isFinished: index < finished,
      bullying: bullyingAnswers[index % bullyingAnswers.length],
    })),
  )
  .map(({ school, grade, name, isFinished, bullying }, index) => ({
    vID: String(index + 1),
    vCOMPLETED: isFinished ? '1' : '0',
    vFINISHED: isFinished ? '1' : '0',
    vATTR1: school,
    vATTR2: grade,
    vATTR3: name,
    vATTR4: '',
    vDATE: '2026-01-01',
    V1: String((index % 3) + 1),
    ...Object.fromEntries(bullyingColumns.map((column, position) => [column, bullying[position]])),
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
