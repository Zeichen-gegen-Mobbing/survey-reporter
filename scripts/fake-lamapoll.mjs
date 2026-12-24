// Fake LamaPoll API for development and tests only, never deployed.
// It stands in for https://app.lamapoll.de/api/v2, so local runs, API tests (Bruno) and end-to-end tests
// (Playwright) need no API key and no real survey data. The API reads its address from LamaPoll__BaseUrl
// (see src/SurveyReporter.Api/local.settings.sample.json).
//
// - Listens on 127.0.0.1 only and accepts any bearer token.
// - Covers only the endpoints and parameters the app uses. Their format follows LamaPoll's documentation
//   (https://app.lamapoll.de/api/v2/index.html). The columns vFINISHED and vATTR1 to vATTR3 with their meaning
//   come from the maintainer's evaluation script.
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

const responses = classes.flatMap(({ school, grade, class: name, finished, unfinished }) =>
  Array.from({ length: finished + unfinished }, (_, index) => ({
    vATTR1: school,
    vATTR2: grade,
    vATTR3: name,
    vFINISHED: index < finished ? '1' : '0',
  })),
);

/** Only the requested columns, all values quoted. Unknown columns are left out; how LamaPoll handles them is not known. */
function csv(variables, delimiter) {
  const columns = variables.split(';').filter((variable) => Object.hasOwn(responses[0], variable));
  const line = (values) => values.map((value) => `"${value.replaceAll('"', '""')}"`).join(delimiter);
  return [columns, ...responses.map((response) => columns.map((column) => response[column]))]
    .map((values) => `${line(values)}\n`)
    .join('');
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
    const variables = url.searchParams.get('variables') ?? Object.keys(responses[0]).join(';');
    return [200, { success: true, code: 200, data: csv(variables, url.searchParams.get('delimiter') ?? ',') }];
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
