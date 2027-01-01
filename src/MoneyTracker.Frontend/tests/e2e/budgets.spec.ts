import { expect, test } from '@playwright/test';
import { installMockApi, signIn } from './support/mock-api';

test.use({ locale: 'en-US' });

test.describe('Budgets (mocked API)', () => {
  test.beforeEach(async ({ page }) => {
    await signIn(page);
  });

  test('a budget groups categories, tracks the month and feeds the projection', async ({
    page,
  }) => {
    await installMockApi(page);
    await page.goto('/forecasts');
    await page.getByRole('tab', { name: /Budgets/ }).click();
    await expect(page.getByRole('heading', { name: 'No budgets yet' })).toBeVisible();

    await page.getByLabel('Name').fill('Food & fun');
    await page.getByLabel('Monthly amount (€)').fill('5000');
    await page.getByRole('checkbox', { name: 'Groceries' }).check({ force: true });
    await page.getByRole('checkbox', { name: 'Leisure' }).check({ force: true });
    await page.getByRole('button', { name: 'Add budget' }).click();

    const item = page.locator('.budget-item');
    await expect(item).toHaveCount(1);
    await expect(item).toContainText('Food & fun');
    await expect(item).toContainText('€5,000 per month');
    await expect(item.locator('.tag')).toHaveText(['Groceries', 'Leisure']);
    await expect(page.locator('.kpi-projection .widget-value')).toHaveText('€5,000.00');
    await expect(page.locator('.budget-unassigned .tag')).toHaveText(['Housing', 'Transport']);

    // A category can belong to one budget only.
    await expect(page.getByRole('checkbox', { name: /Groceries/ })).toBeDisabled();

    await page.goto('/net-worth');
    const breakdown = page.locator('.projection-breakdown').first();
    await expect(breakdown).toContainText('Generic spending (budgets)');
    await expect(breakdown).not.toContainText('Food & fun');
    await expect(breakdown).toContainText('Investments');
  });

  test('without budgets the projection suggests setting them', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/net-worth');

    const link = page.getByRole('link', { name: 'Set monthly budgets →' }).first();
    await expect(link).toBeVisible();
    await link.click();

    await expect(page).toHaveURL(/forecasts\?tab=budgets/);
    await expect(page.getByRole('tab', { name: /Budgets/ })).toHaveAttribute(
      'aria-selected',
      'true',
    );
    await expect(page.getByRole('heading', { name: 'No budgets yet' })).toBeVisible();
  });
});
