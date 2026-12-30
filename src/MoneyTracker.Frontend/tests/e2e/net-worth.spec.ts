import { expect, test } from '@playwright/test';
import { installMockApi, signIn } from './support/mock-api';

test.use({ locale: 'en-US' });

test.describe('Net worth (mocked API)', () => {
  test.beforeEach(async ({ page }) => {
    await signIn(page);
  });

  test('shows totals and lets investments count at invested amount or market value', async ({
    page,
  }) => {
    await installMockApi(page);
    await page.goto('/net-worth');

    const netWorth = page.locator('.kpi-net .widget-value');
    // 3250 + 80 − 420 + 200 + 12400
    await expect(netWorth).toHaveText('€15,510.00');
    await expect(page.locator('.kpi-income .widget-value')).toHaveText('€2,910.00');

    await page.getByRole('button', { name: 'Invested', exact: true }).click();
    await expect(netWorth).toHaveText('€14,110.00');

    await page.reload();
    await expect(netWorth).toHaveText('€14,110.00');
  });

  test('projection starts from the included balances', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/net-worth');

    const card = page.locator('.projection-card').first();
    await expect(card.locator('.projection-breakdown')).toContainText('Starting balances');
    await expect(card.locator('.projection-total')).toBeVisible();
    await expect(card).toContainText('€2,910.00');
  });

  test('adding an account updates the list and the totals', async ({ page }) => {
    await installMockApi(page, { empty: true });
    await page.goto('/net-worth');
    await expect(page.getByRole('heading', { name: 'No accounts yet' })).toBeVisible();

    await page.getByLabel('Name').fill('Main bank');
    await page.getByLabel('Balance (€)').fill('1500');
    await page.getByRole('button', { name: 'Add account' }).click();

    await expect(page.locator('.accounts-table .row-title')).toHaveText('Main bank');
    await expect(page.locator('.kpi-net .widget-value')).toHaveText('€1,500.00');
  });

  test('overview shows the projected cash at month end', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/');

    const card = page.locator('.projection-card');
    await expect(card).toContainText('Projected cash at month end');
    await expect(card.getByRole('link', { name: 'Manage balances →' })).toBeVisible();
  });

  test('a second projection defaults to the end of the year and can change horizon', async ({
    page,
  }) => {
    const api = await installMockApi(page);
    await page.goto('/net-worth');

    const year = new Date().getFullYear();
    const horizon = page.locator('.projection-card').nth(1);
    await expect(horizon).toContainText('Projected cash at the horizon');
    await expect(page.getByLabel('Horizon', { exact: true })).toHaveValue('yearEnd');
    expect(api.requests).toContain(`GET /accounts/projection?date=${year}-12-31`);

    await page.getByLabel('Horizon', { exact: true }).selectOption('nextYearEnd');
    await expect(horizon).toContainText(`31 December ${year + 1}`);
    expect(api.requests).toContain(`GET /accounts/projection?date=${year + 1}-12-31`);

    await page.getByLabel('Horizon', { exact: true }).selectOption('custom');
    await page.getByLabel('Horizon date').fill(`${year + 2}-06-30`);
    await expect(horizon).toContainText(`30 June ${year + 2}`);

    await page.reload();
    await expect(page.getByLabel('Horizon', { exact: true })).toHaveValue('custom');
    await expect(horizon).toContainText(`30 June ${year + 2}`);
  });
});
