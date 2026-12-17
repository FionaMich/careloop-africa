import { api } from './api';

describe('api', () => {
  const realFetch = global.fetch;
  afterEach(() => { global.fetch = realFetch; });

  it('EC_APP_011 a 202 Accepted with no body is a success, not an offline error', async () => {
    global.fetch = jest.fn(async () => new Response(null, { status: 202 })) as unknown as typeof fetch;
    await expect(api.start('0700000101')).resolves.toBeUndefined();
  });

  it('a body is parsed as JSON', async () => {
    global.fetch = jest.fn(async () => new Response(JSON.stringify({ token: 't', status: 'Active' }), { status: 200 })) as unknown as typeof fetch;
    await expect(api.verify('0700000101', '123456', 'test')).resolves.toMatchObject({ token: 't' });
  });
});
