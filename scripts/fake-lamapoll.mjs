// Fake LamaPoll API for development and tests only, never deployed.
// It stands in for https://app.lamapoll.de/api/v2, so local runs, API tests (Bruno) and end-to-end tests
// (Playwright) need no API key and no real survey data. The API reads its address from LamaPoll__BaseUrl
// (see src/SurveyReporter.Api/local.settings.sample.json).
//
// - Listens on 127.0.0.1 only and accepts any bearer token.
// - Covers only the endpoints and parameters the app uses. Their format follows LamaPoll's documentation
//   (https://app.lamapoll.de/api/v2/index.html). The columns vFINISHED and vATTR1 to vATTR3 with their meaning
//   come from the maintainer's evaluation script.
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
];

/**
 * Synthetic free text with everything that CSV has to quote. The line break is a deliberate harder case: LamaPoll
 * documents that it joins the lines by default (useMultiline=false).
 */
const freeText = 'Synthetischer Freitext; mit "Anführungszeichen"\nund Zeilenumbruch';

const responses = classes
  .flatMap(({ school, grade, class: name, finished, unfinished }) =>
    Array.from({ length: finished + unfinished }, (_, index) => ({ school, grade, name, isFinished: index < finished })),
  )
  .map(({ school, grade, name, isFinished }, index) => ({
    vID: String(index + 1),
    vCOMPLETED: isFinished ? '1' : '0',
    vFINISHED: isFinished ? '1' : '0',
    vATTR1: school,
    vATTR2: grade,
    vATTR3: name,
    vATTR4: '',
    vDATE: '2026-01-01',
    // Answer codes. LamaPoll documents -1 and -2 as usual codes for "not answered" and "not seen"; not verified.
    V1: String((index % 3) + 1),
    V14: isFinished ? String((index % 4) + 1) : '-2',
    V15: isFinished ? String((index % 3) + 1) : '-2',
    V93: index % 5 === 0 ? '-1' : String((index % 4) + 1),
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
