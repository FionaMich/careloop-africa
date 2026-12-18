// Words a patient-facing message or a staff page that lists messages must never show (AGENTS.md: discreet by default).
export const revealing = /\b(HIV|ARVs?|viral load|VVU|UKIMWI|CCC|comprehensive care|diabetes|hypertension|tuberculosis|TB)\b/i;
// An E.164 number: phones live only in messaging and patient-api, never on a staff page.
export const e164 = /\+\d{11,13}\b/;
