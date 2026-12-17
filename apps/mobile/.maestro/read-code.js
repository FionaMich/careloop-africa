// Reads the latest six-digit sign-in code for PHONE from the fake gateway's simulator inbox.
const res = http.get(`${GATEWAY}/messaging/v1/simulator/inbox?phone=${encodeURIComponent(PHONE)}`);
const inbox = json(res.body);
const texts = (Array.isArray(inbox) ? inbox : inbox.messages || []).map((m) => m.text || '');
const codes = texts.map((t) => (t.match(/\b(\d{6})\b/) || [])[1]).filter(Boolean);
if (codes.length === 0) throw new Error('no sign-in code in the simulator inbox');
output.code = codes[codes.length - 1];
