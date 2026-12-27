import type { components } from '../api/schema';

type BullyingCount = NonNullable<
  components['schemas']['ClassResponses']['bullying']
>;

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

export function BullyingSummary({
  count,
  finishedResponses,
}: {
  /** `null` if the survey lacks one of the questions. */
  count: BullyingCount | null;
  finishedResponses: number;
}) {
  return (
    <section aria-labelledby="bullying">
      <h3 id="bullying">Mobbing-Situationen</h3>
      {count ? (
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
      ) : (
        <p>
          <strong>Achtung:</strong> Die Mobbing-Situationen können nicht gezählt
          werden, weil in der Umfrage dafür nötige Fragen fehlen. Wende dich an
          die IT.
        </p>
      )}
    </section>
  );
}
