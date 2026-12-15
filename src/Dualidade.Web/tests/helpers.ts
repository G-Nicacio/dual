import { expect, type APIRequestContext } from '@playwright/test';
export const fixturePassword = 'local_fixture_only_42!';
export async function post(request: APIRequestContext, path: string, data: unknown) {
  const csrf = await (await request.get('/api/auth/csrf')).json() as { token: string };
  return request.post(path, { data, headers: { 'X-CSRF-TOKEN': csrf.token } });
}
export async function login(request: APIRequestContext, email = 'gm@dualidade.test') {
  const response = await post(request, '/api/auth/login', { email, password: fixturePassword });
  expect(response.status()).toBe(200);
  return response.json() as Promise<{ id: string; email: string }>;
}
