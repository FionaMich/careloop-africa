// k6: the busiest path, a phone syncing a reading. Run `make up && make seed`, then `make load`.
// Signs in once as Otieno (the persona no other journey binds a phone to) through the fake SMS gateway, then every
// virtual user posts one reading per second. teardown signs the k6 phone out, so a repeat run binds as active again.
// Synthetic data only. The thresholds are the product targets: p95 under 500 ms, under 1 percent errors.
import http from 'k6/http';
import { check, sleep } from 'k6';

const G = __ENV.GATEWAY || 'http://localhost:8080';
const PHONE = __ENV.PHONE || '+254700000102';

export const options = {
  stages: [{ duration: '30s', target: 20 }, { duration: '1m', target: 20 }, { duration: '15s', target: 0 }],
  thresholds: { http_req_duration: ['p(95)<500'], http_req_failed: ['rate<0.01'] },
};

export function setup() {
  const started = http.post(`${G}/patient-api/v1/auth/start`, JSON.stringify({ phone: PHONE }), { headers: { 'Content-Type': 'application/json' } });
  if (started.status !== 202) throw new Error(`auth/start ${started.status}: ${started.body}`);
  const inbox = http.get(`${G}/messaging/v1/simulator/inbox?phone=${encodeURIComponent(PHONE)}`).json();
  const texts = (Array.isArray(inbox) ? inbox : inbox.messages || []).map((m) => m.text || '');
  const code = texts.map((t) => (t.match(/\b(\d{6})\b/) || [])[1]).filter(Boolean).pop();
  if (!code) throw new Error('no sign-in code reached the simulator; run make seed first');
  const verified = http.post(`${G}/patient-api/v1/auth/verify`, JSON.stringify({ phone: PHONE, code, deviceLabel: 'k6' }), { headers: { 'Content-Type': 'application/json' } });
  if (verified.status !== 200) throw new Error(`auth/verify ${verified.status}: ${verified.body}`);
  if (verified.json('status') !== 'Active') throw new Error(`the k6 phone is ${verified.json('status')}: another phone is signed in for ${PHONE}; confirm or revoke it first`);
  return { token: verified.json('token') };
}

export default function (data) {
  const body = JSON.stringify({
    events: [{ clientId: `${__VU}-${__ITER}`, kind: 'reading', payload: { code: '85354-9', systolic: 128, diastolic: 82 }, at: new Date().toISOString() }],
    since: null,
  });
  const res = http.post(`${G}/patient-api/v1/sync`, body, { headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${data.token}` } });
  check(res, { 'sync accepted': (r) => r.status === 200 });
  sleep(1);
}

export function teardown(data) {
  http.post(`${G}/patient-api/v1/me/sign-out`, null, { headers: { Authorization: `Bearer ${data.token}` } });
}
