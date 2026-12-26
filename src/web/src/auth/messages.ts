// The account is the user's own sign-in name, shown only to them (never logged).
export const deniedMessage = (username?: string) =>
  `Dein Konto ${username ? `${username} ` : ''}ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden.`;
export const signInFailedMessage =
  'Die Anmeldung hat nicht geklappt. Versuche es später noch einmal.';
