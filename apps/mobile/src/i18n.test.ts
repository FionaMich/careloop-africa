import { strings, FORBIDDEN } from './i18n';

test('EC_MSG_001 no string the app shows names a condition, medicine, clinic type or result', () => {
  for (const [lang, table] of Object.entries(strings)) {
    for (const [key, text] of Object.entries(table)) {
      const words = text.toLowerCase().split(/[^a-z]+/);
      const hit = FORBIDDEN.find((w) => (w.includes(' ') ? text.toLowerCase().includes(w) : words.includes(w)));
      expect(hit ? `${lang}.${key} reveals "${hit}"` : null).toBeNull();
    }
  }
});

test('EC_APP_010 the notification title says only that there is an update', () => {
  expect(strings.en.pushTitle).toBe('You have an update');
});
