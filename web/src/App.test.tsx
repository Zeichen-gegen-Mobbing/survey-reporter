import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { App } from './App';
import { createApiClient } from './api/client';

function clientReturning(response: Response) {
  return createApiClient('http://localhost/api', () =>
    Promise.resolve(response),
  );
}

describe('App', () => {
  it('shows the greeting from the API', async () => {
    const client = clientReturning(
      Response.json({ message: 'Hallo Welt!' }, { status: 200 }),
    );

    render(<App client={client} />);

    expect(
      screen.getByRole('heading', { name: 'Umfrageauswertung' }),
    ).toBeInTheDocument();
    expect(await screen.findByText('Hallo Welt!')).toBeInTheDocument();
  });

  it('shows an error when the API fails', async () => {
    const client = clientReturning(new Response(null, { status: 500 }));

    render(<App client={client} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die API ist nicht erreichbar.',
    );
  });

  it('shows an error when the API is unreachable', async () => {
    const client = createApiClient('http://localhost/api', () =>
      Promise.reject(new TypeError('Failed to fetch')),
    );

    render(<App client={client} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die API ist nicht erreichbar.',
    );
  });
});
