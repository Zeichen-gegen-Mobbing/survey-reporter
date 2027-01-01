import { describe, expect, it } from 'vitest';
import { fileName } from './reportTitle';

describe('fileName', () => {
  it('has no slash, which browsers replace when they save the file', () => {
    expect(fileName({ school: 'schule-a', grade: '5/6', class: 'a' })).toBe(
      'Umfrageergebnisse (schule-a, 5_6a).pdf',
    );
  });
});
