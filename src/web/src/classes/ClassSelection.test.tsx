import { fireEvent, render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ClassSelection } from './ClassSelection';

const classes = [
  { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 24 },
  { school: 'schule-b', grade: '8', class: 'c', finishedResponses: 12 },
];

const schoolSelect = () => screen.getByRole('combobox', { name: 'Schule' });
const classSelect = () => screen.getByRole('combobox', { name: 'Klasse' });

function choose(select: HTMLElement, name: string) {
  const option = within(select).getByRole<HTMLOptionElement>('option', {
    name,
  });
  fireEvent.change(select, { target: { value: option.value } });
}

const details = () =>
  screen.getAllByRole('definition').map((value) => value.textContent);

describe('ClassSelection', () => {
  it('starts with the overview of all schools', () => {
    render(<ClassSelection classes={classes} />);

    expect(screen.getByRole('cell', { name: 'schule-a' })).toBeVisible();
    expect(screen.getByRole('cell', { name: 'schule-b' })).toBeVisible();
    expect(classSelect()).toBeDisabled();
  });

  it('shows and offers only the classes of the selected school', () => {
    render(<ClassSelection classes={classes} />);

    choose(schoolSelect(), 'schule-b');

    expect(screen.getByRole('cell', { name: 'schule-b' })).toBeVisible();
    expect(screen.queryByRole('cell', { name: 'schule-a' })).toBeNull();
    expect(within(classSelect()).getByText('8C')).toBeInTheDocument();
    expect(within(classSelect()).queryByText('7A')).toBeNull();
  });

  it('shows and announces exactly the selected class', () => {
    render(<ClassSelection classes={classes} />);
    // Screen readers announce only changes in a region that already exists.
    const status = screen.getByRole('status');

    choose(schoolSelect(), 'schule-b');
    choose(classSelect(), '8C');

    expect(details()).toEqual(['schule-b', '8C', '12']);
    expect(status).toHaveTextContent('8C');
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('forgets the class when another school is selected', () => {
    render(<ClassSelection classes={classes} />);
    choose(schoolSelect(), 'schule-a');
    choose(classSelect(), '7A');

    choose(schoolSelect(), 'schule-b');

    expect(classSelect()).toHaveDisplayValue('Alle Klassen');
    expect(screen.getByRole('cell', { name: 'schule-b' })).toBeVisible();
  });

  it('can select a class without school, grade and class', () => {
    render(
      <ClassSelection
        classes={[{ school: '', grade: '', class: '', finishedResponses: 1 }]}
      />,
    );

    choose(schoolSelect(), 'ohne Angabe');
    choose(classSelect(), 'ohne Klassenangabe');

    expect(details()).toEqual(['ohne Angabe', 'ohne Klassenangabe', '1']);
  });

  it('treats spellings of a school that differ only in case as one school', () => {
    render(
      <ClassSelection
        classes={[
          { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 1 },
          { school: 'Schule-A', grade: '7', class: 'b', finishedResponses: 2 },
        ]}
      />,
    );

    choose(schoolSelect(), 'schule-a');
    choose(classSelect(), '7B');

    expect(details()).toEqual(['schule-a', '7B', '2']);
  });

  it('tells classes with the same label apart', () => {
    render(
      <ClassSelection
        classes={[
          { school: 'schule-a', grade: '', class: '7a', finishedResponses: 1 },
          { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 2 },
        ]}
      />,
    );
    choose(schoolSelect(), 'schule-a');

    choose(classSelect(), '7A (Klassenstufe: ohne Angabe, Klasse: 7a)');
    expect(details()).toContain('1');

    choose(classSelect(), '7A (Klassenstufe: 7, Klasse: a)');
    expect(details()).toContain('2');
  });
});
