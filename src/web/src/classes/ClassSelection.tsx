import { useState } from 'react';
import type { components } from '../api/schema';

export type ClassResponses = components['schemas']['ClassResponses'];

interface School {
  name: string;
  classes: ClassResponses[];
}

/** Ignores case like the API, which can return different spellings of a school for its classes. */
function groupBySchool(classes: ClassResponses[]): School[] {
  const schools = new Map<string, School>();
  for (const row of classes) {
    const key = row.school.toLowerCase();
    const school = schools.get(key) ?? { name: row.school, classes: [] };
    school.classes.push(row);
    schools.set(key, school);
  }
  return [...schools.values()];
}

const none = -1;

const orMissing = (value: string) => value || 'ohne Angabe';

/** Different classes can have the same short label, e.g. grade 1 with class 1A and grade 11 with class A. */
function classLabels(classes: ClassResponses[]): string[] {
  const labels = classes.map(
    (row) => `${row.grade}${row.class}`.toUpperCase() || 'ohne Klassenangabe',
  );
  return labels.map((label, index) => {
    const { grade, class: name } = classes[index]!;
    return labels.filter((other) => other === label).length === 1
      ? label
      : `${label} (Klassenstufe: ${orMissing(grade)}, Klasse: ${orMissing(name)})`;
  });
}

/** The selection stays in memory: in the URL it would end up in the browser history. */
export function ClassSelection({ classes }: { classes: ClassResponses[] }) {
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
