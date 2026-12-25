import { fireEvent, render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ClassSelection, type ClassResponses } from './ClassSelection';

// Synthetic classes only.
const classes = [
  { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 24 },
  { school: 'schule-a', grade: '10', class: 'b', finishedResponses: 19 },
  { school: 'schule-b', grade: '7', class: 'a', finishedResponses: 12 },
];

const count = {
  situations: 2,
  frequency: 7,
  duration: 6,
  powerImbalance: 5,
  harm: 4,
  helplessness: 3,
};

type Row = Omit<ClassResponses, 'bullying'> & Partial<ClassResponses>;

const selection = (rows: Row[], missingBullyingVariables: string[] = []) => (
  <ClassSelection
    classes={rows.map((row) => ({ bullying: null, ...row }))}
    missingBullyingVariables={missingBullyingVariables}
    minimumBullyingResponses={5}
  />
);

const schoolSelect = () => screen.getByRole('combobox', { name: 'Schule' });
const classSelect = () => screen.getByRole('combobox', { name: 'Klasse' });

function options(select: HTMLElement) {
  return within(select)
    .getAllByRole('option')
    .map((option) => option.textContent);
}

/** Chooses the option with this text, like a user does. */
function choose(select: HTMLElement, name: string) {
  const option = within(select).getByRole('option', { name });
  fireEvent.change(select, {
    target: { value: (option as HTMLOptionElement).value },
  });
}

const rows = () =>
  screen
    .getAllByRole('row')
    .slice(1)
    .map((row) => Array.from(row.children, (cell) => cell.textContent));

const details = () =>
  screen.getAllByRole('definition').map((value) => value.textContent);

describe('ClassSelection', () => {
  it('starts with all classes and offers every school once', () => {
    render(selection(classes));

    expect(options(schoolSelect())).toEqual([
      'Alle Schulen',
      'schule-a',
      'schule-b',
    ]);
    expect(classSelect()).toBeDisabled();
    expect(rows()).toHaveLength(3);
  });

  it('offers only the classes of the selected school', () => {
    render(selection(classes));

    choose(schoolSelect(), 'schule-a');

    expect(classSelect()).toBeEnabled();
    expect(options(classSelect())).toEqual(['Alle Klassen', '7A', '10B']);
    expect(rows()).toEqual([
      ['schule-a', '7', 'a', '24'],
      ['schule-a', '10', 'b', '19'],
    ]);
  });

  it('shows exactly the selected class', () => {
    render(selection(classes));

    choose(schoolSelect(), 'schule-b');
    choose(classSelect(), '7A');

    expect(
      screen.getByRole('heading', { name: 'Ausgewählte Klasse' }),
    ).toBeInTheDocument();
    expect(details()).toEqual(['schule-b', '7A', '12']);
    expect(
      screen.queryByRole('table', { name: 'Beendete Antworten je Klasse' }),
    ).not.toBeInTheDocument();
  });

  it('announces the selected class in a region that exists before', () => {
    render(selection(classes));
    const status = screen.getByRole('status');
    expect(status).toBeEmptyDOMElement();

    choose(schoolSelect(), 'schule-b');
    choose(classSelect(), '7A');

    expect(status).toHaveTextContent('schule-b');
  });

  it('shows the bullying count and each criterion of the selected class', () => {
    render(
      selection([
        {
          school: 'schule-a',
          grade: '7',
          class: 'a',
          finishedResponses: 24,
          bullying: count,
        },
      ]),
    );
    expect(
      screen.queryByRole('region', { name: 'Mobbing-Situationen' }),
    ).not.toBeInTheDocument();

    choose(schoolSelect(), 'schule-a');
    choose(classSelect(), '7A');

    const summary = screen.getByRole('region', { name: 'Mobbing-Situationen' });
    expect(summary).toHaveTextContent(
      '2 von 24 beendeten Antworten erfüllen alle fünf Kriterien.',
    );
    expect(
      within(summary).getByRole('table', { name: 'Antworten je Kriterium' }),
    ).toBeInTheDocument();
    expect(rows().map(([name, , responses]) => [name, responses])).toEqual([
      ['Häufigkeit', '7 von 24'],
      ['Dauer', '6 von 24'],
      ['Machtungleichgewicht', '5 von 24'],
      ['Verletzung', '4 von 24'],
      ['Hilflosigkeit', '3 von 24'],
    ]);
    // Otherwise screen readers read the whole table on every change of the class.
    expect(screen.getByRole('status')).not.toContainElement(summary);
  });

  it('uses the singular for one bullying situation', () => {
    render(
      selection([
        {
          school: 'schule-a',
          grade: '7',
          class: 'a',
          finishedResponses: 24,
          bullying: { ...count, situations: 1 },
        },
      ]),
    );
    choose(schoolSelect(), 'schule-a');
    choose(classSelect(), '7A');

    expect(
      screen.getByRole('region', { name: 'Mobbing-Situationen' }),
    ).toHaveTextContent(
      '1 von 24 beendeten Antworten erfüllt alle fünf Kriterien.',
    );
  });

  it('says that a small class has no bullying count', () => {
    render(
      selection([
        { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 4 },
      ]),
    );
    choose(schoolSelect(), 'schule-a');
    choose(classSelect(), '7A');

    expect(
      screen.getByRole('region', { name: 'Mobbing-Situationen' }),
    ).toHaveTextContent(
      'Bei weniger als 5 beendeten Antworten wird keine Zahl angezeigt, damit niemand erkennbar wird.',
    );
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('warns if the survey lacks variables instead of showing a count', () => {
    render(selection(classes, ['V15', 'V93']));
    choose(schoolSelect(), 'schule-a');
    choose(classSelect(), '7A');

    expect(
      screen.getByRole('region', { name: 'Mobbing-Situationen' }),
    ).toHaveTextContent(
      'Achtung: Die Mobbing-Situationen können nicht gezählt werden, weil in der Umfrage Fragen fehlen (V15, V93). Wende dich an die IT.',
    );
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('forgets the class when another school is selected', () => {
    render(selection(classes));
    choose(schoolSelect(), 'schule-a');
    choose(classSelect(), '7A');

    choose(schoolSelect(), 'schule-b');

    expect(classSelect()).toHaveDisplayValue('Alle Klassen');
    expect(rows()).toEqual([['schule-b', '7', 'a', '12']]);
  });

  it('goes back to the overview', () => {
    render(selection(classes));
    choose(schoolSelect(), 'schule-a');
    choose(classSelect(), '7A');

    choose(classSelect(), 'Alle Klassen');
    expect(rows()).toHaveLength(2);

    choose(schoolSelect(), 'Alle Schulen');
    expect(rows()).toHaveLength(3);
    expect(classSelect()).toBeDisabled();
  });

  it('can select classes without school, grade or class', () => {
    render(
      selection([
        { school: '', grade: '', class: '', finishedResponses: 1 },
        { school: '', grade: '', class: 'a', finishedResponses: 2 },
        { school: '', grade: '8', class: '', finishedResponses: 3 },
      ]),
    );

    choose(schoolSelect(), 'ohne Angabe');
    expect(options(classSelect())).toEqual([
      'Alle Klassen',
      'ohne Klassenangabe',
      'A',
      '8',
    ]);

    choose(classSelect(), 'ohne Klassenangabe');
    expect(details()).toEqual(['ohne Angabe', 'ohne Klassenangabe', '1']);
  });

  it('treats spellings of a school that differ only in case as one school', () => {
    // The API ignores case per class, so two classes of a school can come with different spellings.
    render(
      selection([
        { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 1 },
        { school: 'Schule-A', grade: '7', class: 'b', finishedResponses: 2 },
      ]),
    );

    expect(options(schoolSelect())).toEqual(['Alle Schulen', 'schule-a']);
    choose(schoolSelect(), 'schule-a');
    choose(classSelect(), '7B');
    expect(details()).toEqual(['schule-a', '7B', '2']);
  });

  it('keeps schools apart that the API keeps apart', () => {
    render(
      selection([
        { school: 'strasse', grade: '7', class: 'a', finishedResponses: 1 },
        { school: 'straße', grade: '7', class: 'a', finishedResponses: 2 },
        { school: 'STRAẞE', grade: '7', class: 'a', finishedResponses: 3 },
      ]),
    );

    expect(options(schoolSelect())).toEqual([
      'Alle Schulen',
      'strasse',
      'straße',
      'STRAẞE',
    ]);
  });

  // Each class as [grade, class]; the number of finished responses is its position, starting at 1.
  it.each([
    {
      name: 'grade and class split differently',
      keys: [
        ['1', '1A'],
        ['11', 'A'],
        ['11', 'b'],
      ],
      labels: [
        '11A (Klassenstufe: 1, Klasse: 1A)',
        '11A (Klassenstufe: 11, Klasse: A)',
        '11B',
      ],
    },
    {
      name: 'an empty grade',
      keys: [
        ['', '7a'],
        ['7', 'a'],
      ],
      labels: [
        '7A (Klassenstufe: ohne Angabe, Klasse: 7a)',
        '7A (Klassenstufe: 7, Klasse: a)',
      ],
    },
    {
      name: 'only whitespace, which HTML hides',
      keys: [
        ['7', 'a'],
        ['7', 'a '],
        ['7', 'a  '],
      ],
      labels: [
        '7A (Klassenstufe: „7“, Klasse: „a“)',
        '7A (Klassenstufe: „7“, Klasse: „a\u00a0“)',
        '7A (Klassenstufe: „7“, Klasse: „a\u00a0\u00a0“)',
      ],
    },
    {
      name: 'a blank instead of an empty class',
      keys: [
        ['', ''],
        ['', ' '],
      ],
      labels: [
        'ohne Klassenangabe (Klassenstufe: „“, Klasse: „“)',
        'ohne Klassenangabe (Klassenstufe: „“, Klasse: „\u00a0“)',
      ],
    },
  ])('tells classes with the same label apart: $name', ({ keys, labels }) => {
    render(
      selection(
        keys.map(([grade = '', name = ''], index) => ({
          school: 'schule-a',
          grade,
          class: name,
          finishedResponses: index + 1,
        })),
      ),
    );
    choose(schoolSelect(), 'schule-a');

    expect(options(classSelect())).toEqual(['Alle Klassen', ...labels]);
    labels.forEach((label, index) => {
      fireEvent.change(classSelect(), { target: { value: String(index) } });
      expect(details()).toEqual(['schule-a', label, String(index + 1)]);
    });
  });
});
