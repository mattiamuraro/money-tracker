import { expect, test, type BrowserContext, type Page } from '@playwright/test';
import { installMockApi } from './support/mock-api';

test.use({ locale: 'en-US' });

async function signInThroughForm(page: Page, rememberMe: boolean): Promise<unknown> {
  await installMockApi(page);
  await page.goto('/login');
  await page.getByLabel('Username', { exact: true }).fill('user');
  await page.getByLabel('Password', { exact: true }).fill('a-valid-password');
  await page.getByRole('checkbox', { name: /Remember me/ }).setChecked(rememberMe);

  const loginRequest = page.waitForRequest('**/api/v1/auth/login');
  await page.getByRole('button', { name: 'Sign In' }).click();
  const body = (await loginRequest).postDataJSON();
  await expect(page).toHaveURL(/\/$/);
  return body;
}

/** Closes every tab of the context and opens a new one: the browser was closed and reopened. */
async function restartBrowser(context: BrowserContext): Promise<Page> {
  for (const open of context.pages()) await open.close();
  const page = await context.newPage();
  await installMockApi(page);
  return page;
}

test.describe('Remember me', () => {
  test('without it the session survives new tabs but not a browser restart', async ({
    page,
    context,
  }) => {
    const body = await signInThroughForm(page, false);
    expect(body).toMatchObject({ username: 'user', rememberMe: false });

    // A new tab while the first one is still open keeps the session.
    const secondTab = await context.newPage();
    await installMockApi(secondTab);
    await secondTab.goto('/transactions');
    await expect(secondTab).toHaveURL(/\/transactions$/);
    await secondTab.close();

    const reopened = await restartBrowser(context);
    const revoke = reopened.waitForRequest('**/api/v1/auth/revoke');
    await reopened.goto('/');
    await expect(reopened).toHaveURL(/\/login$/);
    expect((await revoke).postDataJSON()).toEqual({ refreshToken: 'refresh-token' });
  });

  test('with it the session survives a browser restart and the choice is offered again', async ({
    page,
    context,
  }) => {
    const body = await signInThroughForm(page, true);
    expect(body).toMatchObject({ rememberMe: true });

    const reopened = await restartBrowser(context);
    await reopened.goto('/transactions');
    await expect(reopened).toHaveURL(/\/transactions$/);

    await reopened.getByRole('button', { name: 'Sign out' }).click();
    await expect(reopened).toHaveURL(/\/login$/);
    await expect(reopened.getByRole('checkbox', { name: /Remember me/ })).toBeChecked();
  });
});
