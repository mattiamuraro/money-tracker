import { expect, test } from '@playwright/test';
import { installMockApi, signIn } from './support/mock-api';

test.use({ locale: 'en-US' });

test.describe('Recurring forecast search (mocked API)', () => {
  test.beforeEach(async ({ page }) => {
    await signIn(page);
  });

  test('filters recurring expenses by description or category', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/forecasts');

    const rows = page.locator('.definitions-table tbody tr');
    await expect(rows).toHaveCount(3);

    const search = page.getByRole('searchbox', {
      name: 'Search recurring expenses by description or category',
    });
    await search.fill('INSUR');
    await expect(rows).toHaveCount(1);
    await expect(rows).toContainText('Car insurance');
    await expect(page.getByText('1 of 3 items')).toBeVisible();

    await search.fill('housing');
    await expect(rows).toHaveCount(1);
    await expect(rows).toContainText('Internet');

    await search.fill('nothing like this');
    await expect(page.getByText('Nothing matches "nothing like this".')).toBeVisible();
    await page.getByRole('button', { name: 'Clear filters' }).click();
    await expect(rows).toHaveCount(3);
  });
});
