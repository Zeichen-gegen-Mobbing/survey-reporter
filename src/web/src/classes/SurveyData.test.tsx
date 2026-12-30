import { act, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { SurveyData } from './SurveyData';

function pendingRequest() {
  let resolve: (data: string) => void = () => {};
  const response = new Promise<{ data: string; response: Response }>((done) => {
    resolve = (data) => done({ data, response: new Response() });
  });
  return {
    request: () => response,
    answer: (data: string) => act(async () => resolve(data)),
  };
}

describe('SurveyData', () => {
  it('ignores the late answer to an earlier request', async () => {
    const first = pendingRequest();
    const second = pendingRequest();
    const view = (request: typeof first.request) => (
      <SurveyData request={request} username="user@example.invalid">
        {(data) => <p>{data}</p>}
      </SurveyData>
    );
    const { rerender } = render(view(first.request));

    rerender(view(second.request));
    await second.answer('second class');
    await first.answer('first class');

    expect(screen.getByText('second class')).toBeInTheDocument();
  });
});
