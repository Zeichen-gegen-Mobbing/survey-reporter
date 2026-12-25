import { useState } from 'react';
import type { components } from '../api/schema';
import { BullyingSummary } from './BullyingSummary';

type ClassList = components['schemas']['ClassList'];
export type ClassResponses = ClassList['classes'][number];

interface School {
  name: string;
  classes: ClassResponses[];
}

/**
 * Groups the classes by school. Case is ignored like in the API, which returns the first spelling it finds per
 * class, so classes of one school can have different spellings. The key has both cases, because
 * toUpperCase turns ß into SS and toLowerCase turns ẞ into ß, which the API keeps apart.
 */
function groupBySchool(classes: ClassResponses[]): School[] {
  const schools = new Map<string, School>();
  for (const row of classes) {
    const key = JSON.stringify([
      row.school.toLowerCase(),
      row.school.toUpperCase(),
    ]);
    const school = schools.get(key) ?? { name: row.school, classes: [] };
    school.classes.push(row);
    schools.set(key, school);
  }
  return [...schools.values()];
}

/** The index if nothing is selected. */
const none = -1;

const orMissing = (value: string) => value || 'ohne Angabe';

/** The text as HTML shows it: without outer whitespace and with single spaces. */
const visible = (text: string) => text.trim().replace(/\s+/g, ' ');

/** The value in quotes, with spaces that HTML doesn't collapse. */
const quoted = (value: string) => `„${value.replace(/\s/g, '\u00a0')}“`;

/** Grade and class in upper case, e.g. 7A, like in the maintainer's manual evaluation. */
const shortLabel = (row: ClassResponses) =>
  visible(`${row.grade}${row.class}`).toUpperCase() || 'ohne Klassenangabe';

const longLabel = (row: ClassResponses, format: (value: string) => string) =>
  `${shortLabel(row)} (Klassenstufe: ${format(row.grade)}, Klasse: ${format(row.class)})`;

/**
 * The labels of a school's classes. Different classes can have the same short label, e.g. grade 1 with class 1A
 * and grade 11 with class A. Those also get their grade and class, in quotes if they differ only in whitespace.
 */
function classLabels(classes: ClassResponses[]): string[] {
  const plain = (row: ClassResponses) =>
    longLabel(row, (value) => orMissing(visible(value)));
  const isUnique = (
    label: (row: ClassResponses) => string,
    row: ClassResponses,
  ) => classes.filter((other) => label(other) === label(row)).length === 1;

  return classes.map((row) => {
    if (isUnique(shortLabel, row)) {
      return shortLabel(row);
    }
    return isUnique(plain, row) ? plain(row) : longLabel(row, quoted);
  });
}

/**
 * Selects a school and one of its classes. Shows the overview until a class is selected, then only this class.
 * The selection stays in memory: in the URL it would end up in the browser history.
 */
export function ClassSelection({
  classes,
  missingBullyingVariables,
  minimumBullyingResponses,
}: ClassList) {
  // Selected by index, because school, grade and class can be empty.
  const [schoolIndex, setSchoolIndex] = useState(none);
  const [classIndex, setClassIndex] = useState(none);
  const schools = groupBySchool(classes);
  const school = schools[schoolIndex];
  const selected = school?.classes[classIndex];
  const labels = classLabels(school?.classes ?? []);

  return (
    <>
      <p>
        <label htmlFor="school">Schule</label>{' '}
        <select
          id="school"
          value={schoolIndex}
          onChange={(event) => {
            setSchoolIndex(Number(event.target.value));
            setClassIndex(none);
          }}
        >
          <option value={none}>Alle Schulen</option>
          {schools.map(({ name }, index) => (
            <option key={index} value={index}>
              {orMissing(name)}
            </option>
          ))}
        </select>
      </p>
      <p>
        <label htmlFor="class">Klasse</label>{' '}
        <select
          id="class"
          disabled={!school}
          value={classIndex}
          onChange={(event) => setClassIndex(Number(event.target.value))}
        >
          <option value={none}>Alle Klassen</option>
          {labels.map((label, index) => (
            <option key={index} value={index}>
              {label}
            </option>
          ))}
        </select>
      </p>
      {/* Always rendered, so that screen readers announce the selected class. */}
      <div role="status">
        {school && selected && (
          <>
            <h2>Ausgewählte Klasse</h2>
            <dl>
              <dt>Schule</dt>
              <dd>{orMissing(school.name)}</dd>
              <dt>Klasse</dt>
              <dd>{labels[classIndex]}</dd>
              <dt>Beendete Antworten</dt>
              <dd>{selected.finishedResponses}</dd>
            </dl>
          </>
        )}
      </div>
      {/* Outside the status region, so that screen readers don't read the whole table on every change. */}
      {selected && (
        <BullyingSummary
          count={selected.bullying}
          finishedResponses={selected.finishedResponses}
          missingVariables={missingBullyingVariables}
          minimumResponses={minimumBullyingResponses}
        />
      )}
      {!selected && <ClassTable classes={school?.classes ?? classes} />}
    </>
  );
}

function ClassTable({ classes }: { classes: ClassResponses[] }) {
  return (
    <table>
      <caption>Beendete Antworten je Klasse</caption>
      <thead>
        <tr>
          <th scope="col">Schule</th>
          <th scope="col">Klassenstufe</th>
          <th scope="col">Klasse</th>
          <th scope="col">Beendete Antworten</th>
        </tr>
      </thead>
      <tbody>
        {classes.map((row) => (
          <tr key={JSON.stringify([row.school, row.grade, row.class])}>
            <td>{orMissing(row.school)}</td>
            <td>{orMissing(row.grade)}</td>
            <td>{orMissing(row.class)}</td>
            <td>{row.finishedResponses}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
