import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { App } from './App';
import type { Auth } from './auth/auth';

const signedOut: Auth = {
  start: vi.fn(() => Promise.resolve({ status: 'signedOut' as const })),
  signIn: vi.fn(() => Promise.resolve()),
  signOut: vi.fn(() => Promise.resolve()),
  getAccessToken: vi.fn(() => Promise.resolve('[ACCESS_TOKEN]')),
};

describe('App', () => {
  it('shows the heading and the sign-in', async () => {
    render(<App auth={signedOut} />);

    expect(
      screen.getByRole('heading', { name: 'Umfrageauswertung' }),
    ).toBeInTheDocument();
    expect(
      await screen.findByRole('button', { name: 'Anmelden' }),
    ).toBeInTheDocument();
  });
});
