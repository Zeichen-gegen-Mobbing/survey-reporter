export function isAuthorized(authorization, key) {
  return key ? authorization === `Bearer ${key}` : /^Bearer \S/.test(authorization ?? '');
}
