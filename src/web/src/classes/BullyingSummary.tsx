import type { components } from '../api/schema';

type ClassList = components['schemas']['ClassList'];
type BullyingCount = NonNullable<ClassList['classes'][number]['bullying']>;

/** The criteria in the order of the questionnaire, with the answers that meet them. */
const criteria: {
  key: Exclude<keyof BullyingCount, 'situations'>;
  name: string;
  metBy: string;
}[] = [
  {
    key: 'frequency',
    name: 'Häufigkeit',
    metBy: 'mindestens einmal pro Woche betroffen',
  },
  {
    key: 'duration',
    name: 'Dauer',
    metBy: 'seit mindestens einem Monat',
  },
  {
    key: 'powerImbalance',
    name: 'Machtungleichgewicht',
    metBy:
      'mehr als eine Person, oder eine Person, die stärker, älter, beliebter oder schlauer ist oder ein anderes Merkmal hat',
  },
  {
    key: 'harm',
    name: 'Verletzung',
    metBy: 'verletzend oder eher verletzend',
  },
  {
    key: 'helplessness',
    name: 'Hilflosigkeit',
    metBy: 'fühlt sich hilflos oder glaubt nicht, es allein beenden zu können',
  },
];

/** The bullying count of a class, or why there is none. */
export function BullyingSummary({
  count,
  finishedResponses,
  missingVariables,
  minimumResponses,
}: {
  count: BullyingCount | null;
  finishedResponses: number;
  missingVariables: string[];
  minimumResponses: number;
}) {
  return (
    <section aria-labelledby="bullying">
      <h2 id="bullying">Mobbing-Situationen</h2>
      {missingVariables.length > 0 ? (
        <p>
          <strong>Achtung:</strong> Die Mobbing-Situationen können nicht gezählt
          werden, weil in der Umfrage Fragen fehlen (
          {missingVariables.join(', ')}). Wende dich an die IT.
        </p>
      ) : count === null ? (
        <p>
          Bei weniger als {minimumResponses} beendeten Antworten wird keine Zahl
          angezeigt, damit niemand erkennbar wird.
        </p>
      ) : (
        <>
          <p>
            <strong>
              {count.situations} von {finishedResponses}
            </strong>{' '}
            beendeten Antworten{' '}
            {count.situations === 1 ? 'erfüllt' : 'erfüllen'} alle fünf
            Kriterien. Jede davon zählt als eine Mobbing-Situation.
          </p>
          <table>
            <caption>Antworten je Kriterium</caption>
            <thead>
              <tr>
                <th scope="col">Kriterium</th>
                <th scope="col">Erfüllt bei</th>
                <th scope="col">Beendete Antworten</th>
              </tr>
            </thead>
            <tbody>
              {criteria.map(({ key, name, metBy }) => (
                <tr key={key}>
                  <th scope="row">{name}</th>
                  <td>{metBy}</td>
                  <td>
                    {count[key]} von {finishedResponses}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </section>
  );
}
