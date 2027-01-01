import assert from 'node:assert/strict';
import { test } from 'node:test';
import { isAuthorized } from './isAuthorized.js';

test('with a configured key, only that key is accepted', () => {
  assert.equal(isAuthorized('Bearer [API_KEY]', '[API_KEY]'), true);
  assert.equal(isAuthorized('Bearer [OTHER_KEY]', '[API_KEY]'), false);
  assert.equal(isAuthorized('[API_KEY]', '[API_KEY]'), false);
  assert.equal(isAuthorized(null, '[API_KEY]'), false);
});

test('without a configured key, any bearer token is accepted', () => {
  assert.equal(isAuthorized('Bearer [ANY_KEY]', undefined), true);
  assert.equal(isAuthorized('Bearer ', undefined), false);
  assert.equal(isAuthorized(null, undefined), false);
});
