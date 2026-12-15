import { test, expect, type APIRequestContext } from '@playwright/test';
export const fixturePassword = 'local_fixture_only_42!';
export async function post(request: APIRequestContext, path: string, data: unknown) {
  const csrf = await (await request.get('/api/auth/csrf')).json() as { token: string };
  return request.post(path, { data, headers: { 'X-CSRF-TOKEN': csrf.token } });
}
export async function login(request: APIRequestContext, email = 'gm@dualidade.test') {
  let response = await post(request, '/api/auth/login', { email, password: fixturePassword });
  if (response.status() === 429) {
    // A suíte cresceu além de uma janela de login. Respeitar o limitador real, sem relaxar a aplicação.
    test.info().setTimeout(test.info().timeout + 65_000);
    await expect.poll(async () => { response = await post(request, '/api/auth/login', { email, password: fixturePassword }); return response.status(); },
      { timeout: 65_000, intervals: [1000, 2000, 5000, 10000], message: 'Aguardar a janela real do limitador de login' }).not.toBe(429);
  }
  expect(response.status()).toBe(200);
  return response.json() as Promise<{ id: string; email: string }>;
}
