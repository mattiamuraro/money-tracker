import { expect, test } from '@playwright/test';
import { installMockApi, signIn } from './support/mock-api';

test.use({ locale: 'en-US' });

test.describe('Receivables (mocked API)', () => {
  test.beforeEach(async ({ page }) => {
    await signIn(page);
  });

  test('adding a receivable with reason, debtor, amount and dates', async ({ page }) => {
    await installMockApi(page, { empty: true });
    await page.goto('/receivables');
    await expect(page.getByRole('heading', { name: 'No open receivables' })).toBeVisible();

    await page.getByLabel('Reason').fill('Rent deposit');
    await page.getByLabel('From').fill('Landlord');
    await page.getByLabel('Amount (€)').fill('800');
    await page.getByLabel('Start date').fill('2026-01-15');
    await page.getByLabel('Expected close date').fill('2027-06-30');
    await page.getByRole('button', { name: 'Add receivable' }).click();

    const row = page.locator('.receivables-table tbody tr');
    await expect(row).toHaveCount(1);
    await expect(row).toContainText('Rent deposit');
    await expect(row).toContainText('Landlord');
    await expect(row).toContainText('€800.00');
    await expect(page.locator('.kpi-income .widget-value')).toHaveText('€800.00');
  });

  test('marking as collected moves it to the collected list, undo reopens it', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/receivables');
    await expect(page.locator('.kpi-income .widget-value')).toHaveText('€200.00');

    await page.getByRole('button', { name: 'Mark Concert tickets as collected' }).click();
    await expect(page.getByRole('heading', { name: 'No open receivables' })).toBeVisible();
    await expect(page.locator('.kpi-income .widget-value')).toHaveText('€0.00');

    await page.getByRole('button', { name: 'Undo' }).click();
    await expect(page.locator('.receivables-table tbody tr')).toHaveCount(1);
  });

  test('open receivables count in the net worth and in the projections', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/net-worth');

    await expect(page.locator('.kpi-net .widget-value')).toHaveText('€15,510.00');
    await expect(page.locator('.projection-breakdown').first()).toContainText('Open receivables');
  });
});
