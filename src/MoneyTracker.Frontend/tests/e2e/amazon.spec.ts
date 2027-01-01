import { expect, test } from '@playwright/test';
import { installMockApi, signIn } from './support/mock-api';

test.use({ locale: 'en-US' });

const pad = (n: number) => String(n).padStart(2, '0');
const day = (d: number) => {
  const now = new Date();
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(d)}`;
};

test.describe('Amazon reconciliation (mocked API)', () => {
  test.beforeEach(async ({ page }) => {
    await signIn(page);
  });

  test('imports the export, pairs card payments, confirms categories and undoes', async ({
    page,
  }) => {
    const api = await installMockApi(page);
    const cardPayment = (id: string, description: string, amount: number, date: string) => ({
      id,
      description,
      paymentCategoryId: 'cat-home',
      category: 'Housing',
      forecastOccurrenceId: null,
      forecastExpectedDate: null,
      amount,
      date: `${date}T00:00:00`,
      isOneShot: true,
    });
    api.state.payments.push(
      cardPayment('amz-1', 'AMAZON MKTPLACE', 23.4, day(5)),
      cardPayment('amz-2', 'AMZN Digital', 4.99, day(6)),
    );

    await page.goto('/transactions');
    // It lives inside the expenses: no menu entry, no tab of its own.
    await expect(page.getByRole('link', { name: 'Amazon' })).toHaveCount(0);
    await expect(page.getByRole('tab', { name: /Amazon/ })).toHaveCount(0);
    await expect(page.getByRole('tab', { name: /Payments/ })).toHaveAttribute(
      'aria-selected',
      'true',
    );
    await page.getByRole('button', { name: 'Reconcile Amazon' }).click();
    await expect(page.getByRole('heading', { name: 'Amazon reconciliation' })).toBeVisible();
    await expect(page.getByRole('link', { name: /Export Amazon/ })).toHaveAttribute(
      'href',
      /^javascript:/,
    );

    await page.getByLabel('Exported data').fill('not an export');
    await page
      .locator('.amazon-setup')
      .getByRole('button', { name: 'Import', exact: true })
      .click();
    await expect(page.getByRole('alert')).toContainText('This is not an export');

    const exported = {
      version: 1,
      orders: [
        { orderNumber: '402-1111111-1111111', items: [{ title: 'USB-C cable 2m', price: 23.4 }] },
        { orderNumber: '402-2222222-2222222', items: [{ title: 'Gift wrap' }] },
      ],
      charges: [
        { orderNumber: '402-1111111-1111111', date: day(3), amount: 23.4 },
        { orderNumber: '402-2222222-2222222', date: day(4), amount: 15 },
        { orderNumber: '402-2222222-2222222', date: day(8), amount: -15 },
      ],
    };
    await page.getByLabel('Exported data').fill(JSON.stringify(exported));
    await page
      .locator('.amazon-setup')
      .getByRole('button', { name: 'Import', exact: true })
      .click();
    await expect(page.getByRole('status').filter({ hasText: 'new charges' })).toContainText(
      '2 new charges, 0 already imported, 1 refunds skipped.',
    );

    await page.getByRole('button', { name: 'Go to pairing →' }).click();
    const pairs = page.locator('.amazon-pair');
    await expect(pairs).toHaveCount(2);
    await expect(pairs.nth(0)).toContainText('AMAZON MKTPLACE');
    await expect(pairs.nth(0)).toContainText('USB-C cable 2m');
    await expect(pairs.nth(1)).not.toHaveClass(/is-paired/);
    await expect(page.locator('.amazon-summary')).toContainText('Paired: 1');

    const tray = page.locator('.amazon-tray-item');
    await expect(tray).toHaveCount(1);
    await expect(tray).toContainText('Gift wrap');
    await tray.getByRole('button', { name: 'Ignore' }).click();
    await expect(page.getByText('Every charge has its payment.')).toBeVisible();

    await page.getByRole('button', { name: 'Next: categories →' }).click();
    await page.getByLabel('Category of AMAZON MKTPLACE').selectOption({ label: 'Leisure' });
    await expect(page.getByText('1 payments will be updated and 1 charges ignored')).toBeVisible();
    await page.getByRole('button', { name: 'Confirm and save' }).click();

    await expect(page.getByText('Saved: 1 paired, 1 categories changed, 1 ignored.')).toBeVisible();
    const saved = api.state.payments.find((p) => p.id === 'amz-1')!;
    expect(saved.description).toBe('Amazon - USB-C cable 2m');
    expect(saved.category).toBe('Leisure');
    await expect(page.getByRole('button', { name: 'Go to pairing →' })).toHaveCount(0);

    await page.getByRole('button', { name: 'Undo' }).click();
    await expect(page.getByText('Reconciliation undone.')).toBeVisible();
    expect(api.state.payments.find((p) => p.id === 'amz-1')!.description).toBe('AMAZON MKTPLACE');
    await expect(page.getByRole('button', { name: 'Go to pairing →' })).toBeVisible();

    // Back to the expenses list: it shows the restored payment and the pending charges.
    await page.getByRole('button', { name: '← Back to payments' }).click();
    await expect(page.getByText('AMAZON MKTPLACE')).toBeVisible();
    await expect(page.getByRole('button', { name: /Reconcile Amazon/ })).toContainText('2');
  });
});
