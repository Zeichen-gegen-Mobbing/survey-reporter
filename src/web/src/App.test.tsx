import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { App } from './App';

describe('App', () => {
  it('shows the heading', () => {
    render(<App />);

    expect(
      screen.getByRole('heading', { name: 'Umfrageauswertung' }),
    ).toBeInTheDocument();
  });

  it('no longer shows the Hello World greeting', () => {
    render(<App />);

    expect(screen.queryByText('Hallo Welt!')).not.toBeInTheDocument();
  });
});
