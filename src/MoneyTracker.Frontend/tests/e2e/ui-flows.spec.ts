import { expect, test } from '@playwright/test';
import { installMockApi, signIn } from './support/mock-api';

const monthLabel = (offset: number) => {
  const now = new Date();
  return new Intl.DateTimeFormat('en-US', { month: 'long', year: 'numeric' }).format(
    new Date(now.getFullYear(), now.getMonth() + offset, 1),
  );
};

test.use({ locale: 'en-US' });

test.describe('UI flows (mocked API)', () => {
  test.beforeEach(async ({ page }) => {
    await signIn(page);
  });

  test('overview separates recorded and pending amounts', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/');

    const income = page.locator('.kpi-income');
    await expect(income.locator('.widget-value')).toHaveText('€2,489.99');
    await expect(income).toContainText('€600.00 expected');
    await expect(page.locator('.kpi-expense')).toContainText('€74.90 still pending');
    await expect(page.getByRole('heading', { name: 'Coming up' })).toBeVisible();
  });

  test('month navigation keeps payments and incomes on the same month', async ({ page }) => {
    const api = await installMockApi(page);
    await page.goto('/transactions');
    await expect(
      page.getByRole('heading', { name: `Payments in ${monthLabel(0)}`, exact: true }),
    ).toBeVisible();

    await page.getByRole('button', { name: 'Previous month' }).click();
    await expect(
      page.getByRole('heading', { name: `Payments in ${monthLabel(-1)}`, exact: true }),
    ).toBeVisible();
    await expect(page.getByRole('button', { name: 'This month' })).toBeVisible();

    await page.getByRole('tab', { name: /Incomes/ }).click();
    await expect(
      page.getByRole('heading', { name: `Incomes in ${monthLabel(-1)}`, exact: true }),
    ).toBeVisible();
    await expect
      .poll(() => api.requests.some((r) => r.startsWith('GET /incomes') && r.includes('month=')))
      .toBe(true);

    await page.getByRole('button', { name: 'This month' }).click();
    await expect(
      page.getByRole('heading', { name: `Incomes in ${monthLabel(0)}`, exact: true }),
    ).toBeVisible();
    await expect(page.locator('table.data-table tbody tr')).toHaveCount(3); // 2 recorded + 1 expected
  });

  test('filters apply instantly to recorded and expected payments', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/transactions');
    const rows = page.locator('table.data-table tbody tr');
    await expect(rows).toHaveCount(10);

    await page.getByLabel('Filter by category').selectOption({ label: 'Housing' });
    await expect(rows).toHaveCount(4); // rent, electricity, phone + pending internet
    await page.getByLabel('Search description').fill('rent');
    await expect(rows).toHaveCount(1);
    await expect(page.getByText('1 of 10 rows (filtered)')).toBeVisible();

    await page.getByRole('button', { name: 'Clear filters' }).first().click();
    await expect(rows).toHaveCount(10);
  });

  test('deleting asks for confirmation, Escape cancels, success shows a toast', async ({
    page,
  }) => {
    const api = await installMockApi(page);
    await page.goto('/transactions');

    await page.getByRole('button', { name: 'Delete Coop' }).click();
    const dialog = page.getByRole('alertdialog');
    await expect(dialog).toContainText('Delete "Coop"?');
    await expect(dialog.getByRole('button', { name: 'Cancel' })).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(dialog).toBeHidden();
    expect(api.requests.some((r) => r.startsWith('DELETE'))).toBe(false);

    await page.getByRole('button', { name: 'Delete Coop' }).click();
    await dialog.getByRole('button', { name: 'Delete', exact: true }).click();
    await expect(page.getByRole('status').filter({ hasText: 'Payment deleted.' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Delete Coop' })).toHaveCount(0);
  });

  test('deleting a payment linked to a past forecast offers skip or keep pending in one dialog', async ({
    page,
  }) => {
    const api = await installMockApi(page);
    await page.goto('/transactions');

    await page.getByRole('button', { name: 'Delete Phone bill' }).click();
    const dialog = page.getByRole('alertdialog');
    await expect(dialog).toContainText('recorded for a forecast');
    await dialog.getByRole('button', { name: 'Delete & skip forecast' }).click();

    await expect
      .poll(() => api.requests.find((r) => r.startsWith('DELETE /payments/')))
      .toContain('occurrenceAction=Skip');
  });

  test('editing highlights the row and focuses the form', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/transactions');

    await page.getByRole('button', { name: 'Edit Cinema' }).click();
    await expect(page.getByRole('heading', { name: 'Edit payment' })).toBeVisible();
    await expect(page.getByLabel('Description', { exact: true })).toBeFocused();
    await expect(page.getByLabel('Description', { exact: true })).toHaveValue('Cinema');
    await expect(page.locator('tr.row-editing')).toContainText('Cinema');
  });

  test('API conflicts show the server explanation', async ({ page }) => {
    await installMockApi(page);
    await page.goto('/categories');

    await page.getByRole('button', { name: 'Delete Groceries' }).click();
    await page
      .getByRole('alertdialog')
      .getByRole('button', { name: 'Delete', exact: true })
      .click();
    await expect(page.getByRole('alert')).toContainText(
      'Cannot delete a category that has associated payments',
    );
  });

  test('category code is upper-cased while typing', async ({ page }) => {
    const api = await installMockApi(page);
    await page.goto('/categories');

    await page.getByLabel('Name').fill('Health');
    await page.getByLabel('Short code').fill('hlth');
    await expect(page.getByLabel('Short code')).toHaveValue('HLTH');
    await page.getByRole('button', { name: 'Add category' }).click();

    await expect(
      page.getByRole('status').filter({ hasText: 'Category created successfully.' }),
    ).toBeVisible();
    await expect(page.getByRole('cell', { name: 'Health', exact: true })).toBeVisible();
    expect(api.state.categories.some((c) => c.code === 'HLTH')).toBe(true);
  });

  test('first run guides the user to create a category', async ({ page }) => {
    await installMockApi(page, { empty: true });
    await page.goto('/');
    await expect(page.getByText('Start by creating a category')).toBeVisible();
    await page.getByRole('link', { name: 'Create category' }).click();
    await expect(page).toHaveURL(/\/categories$/);
  });

  test('a deleted payment can be restored from the toast', async ({ page }) => {
    const api = await installMockApi(page);
    await page.goto('/transactions');

    await page.getByRole('button', { name: 'Delete Coop' }).click();
    await page
      .getByRole('alertdialog')
      .getByRole('button', { name: 'Delete', exact: true })
      .click();
    const toast = page.getByRole('status').filter({ hasText: 'Payment deleted.' });
    await expect(toast).toBeVisible();
    await expect(page.getByRole('button', { name: 'Delete Coop' })).toHaveCount(0);

    await toast.getByRole('button', { name: 'Undo' }).click();
    await expect(page.getByRole('button', { name: 'Delete Coop' })).toBeVisible();
    await expect(page.getByRole('status').filter({ hasText: 'Payment restored.' })).toBeVisible();
    expect(api.requests.some((r) => /^POST \/payments\/[^/]+\/restore$/.test(r))).toBe(true);
  });

  test('a discarded forecast can be moved back to pending', async ({ page }) => {
    const api = await installMockApi(page);
    await page.goto('/transactions');

    await page.getByRole('button', { name: 'Discard Gym membership' }).click();
    await page.getByRole('alertdialog').getByRole('button', { name: 'Discard' }).click();
    await expect(page.getByRole('button', { name: 'Discard Gym membership' })).toHaveCount(0);

    await page.getByRole('status').getByRole('button', { name: 'Undo' }).click();
    await expect(page.getByRole('button', { name: 'Discard Gym membership' })).toBeVisible();
    expect(api.requests.some((r) => /\/occurrences\/[^/]+\/reopen$/.test(r))).toBe(true);
  });

  test('a deleted recurring expense can be restored from the toast', async ({ page }) => {
    const api = await installMockApi(page);
    await page.goto('/forecasts');

    await page.getByRole('button', { name: 'Delete Gym membership' }).click();
    await page
      .getByRole('alertdialog')
      .getByRole('button', { name: 'Delete', exact: true })
      .click();
    await expect(page.getByRole('button', { name: 'Delete Gym membership' })).toHaveCount(0);

    await page.getByRole('status').getByRole('button', { name: 'Undo' }).click();
    await expect(page.getByRole('button', { name: 'Delete Gym membership' })).toBeVisible();
    expect(
      api.requests.some((r) => /^POST \/forecast-expenses\/definitions\/[^/]+\/restore$/.test(r)),
    ).toBe(true);
  });

  test('overview shows the next 7 days across months and records from there', async ({ page }) => {
    const api = await installMockApi(page);
    const now = new Date();
    const soon = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 3);
    const soonIso = `${soon.getFullYear()}-${String(soon.getMonth() + 1).padStart(2, '0')}-${String(soon.getDate()).padStart(2, '0')}`;
    api.state.occurrences.push({
      id: 'occ-soon',
      forecastDefinitionId: 'def-insurance',
      description: 'Car insurance',
      amount: 120,
      expectedDate: soonIso,
      isIncome: false,
      paymentCategoryId: 'cat-move',
      category: 'Transport',
    });
    await page.goto('/');

    const card = page.locator('.upcoming-card');
    await expect(card.getByText('Car insurance')).toBeVisible();
    await expect
      .poll(() => api.requests.some((r) => r.startsWith('GET /forecast-expenses?startDate=')))
      .toBe(true);

    await card.getByRole('button', { name: 'Record Car insurance' }).click();
    await expect(page).toHaveURL(/\/transactions/);
    await expect(page.getByRole('heading', { name: 'Record expected payment' })).toBeVisible();
    await expect(page.getByLabel('Amount (€)')).toHaveValue('120');
  });

  test('the interface can be switched to Italian', async ({ page }) => {
    await page.addInitScript(() => {
      if (!localStorage.getItem('money-tracker.lang'))
        localStorage.setItem('money-tracker.lang', 'it');
    });
    await installMockApi(page);
    await page.goto('/');

    await expect(page.getByRole('heading', { name: 'Il tuo mese in sintesi' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'Movimenti' })).toBeVisible();
    await expect(page.locator('html')).toHaveAttribute('lang', 'it');
    await expect(page.locator('.kpi-income .widget-value')).toHaveText(/2\.489,99\s€/);

    await page.getByRole('combobox', { name: 'Lingua' }).selectOption('en');
    await expect(page.getByRole('heading', { name: 'Your month at a glance' })).toBeVisible();
  });

  test('import is a tab of transactions, also reached from the old /import URL', async ({
    page,
  }) => {
    await installMockApi(page);
    await page.goto('/import');
    await expect(page).toHaveURL(/\/transactions\?tab=import$/);
    await expect(page.getByRole('tab', { name: 'Import' })).toHaveAttribute(
      'aria-selected',
      'true',
    );
    await expect(page.getByRole('heading', { name: 'Import history' })).toBeVisible();
    await expect(page.getByRole('navigation').getByRole('link', { name: 'Import' })).toHaveCount(0);

    await page.getByRole('tab', { name: 'Payments' }).click();
    await page.getByRole('tab', { name: 'Import' }).click();
    await expect(page.getByTestId('import-file-input')).toBeAttached();
  });

  test('history import previews the file and imports only when every row is valid', async ({
    page,
  }) => {
    const api = await installMockApi(page);
    await page.goto('/transactions?tab=import');
    const fileInput = page.getByTestId('import-file-input');
    const confirm = page.getByTestId('import-confirm');

    await fileInput.setInputFiles({
      name: 'history.xlsx',
      mimeType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
      buffer: Buffer.from('bad rows'),
    });
    await expect(page.getByText('1 row has errors')).toBeVisible();
    await expect(page.getByText('Invalid date.')).toBeVisible();
    await expect(confirm).toBeDisabled();
    await expect(confirm).toHaveText('Fix the errors to import');

    await fileInput.setInputFiles({
      name: 'history.xlsx',
      mimeType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
      buffer: Buffer.from('fixed rows'),
    });
    await expect(page.getByText('New categories to create')).toBeVisible();
    await expect(confirm).toHaveText('Import 2 transactions');

    await confirm.click();
    await expect(page.getByText('Import completed')).toBeVisible();
    await expect(page.getByText('New categories: Restaurants.')).toBeVisible();
    expect(api.uploads.filter((u) => u.path === '/imports/transactions/preview')).toHaveLength(2);
    expect(api.uploads.at(-1)).toEqual({
      path: '/imports/transactions',
      options: { sheets: ['Movimenti'], includePossibleDuplicates: false },
    });
  });

  test('a workbook with one sheet per month lets the user choose which sheets to import', async ({
    page,
  }) => {
    const api = await installMockApi(page);
    await page.goto('/transactions?tab=import');

    await page.getByTestId('import-file-input').setInputFiles({
      name: 'storico-mensile.xlsx',
      mimeType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
      buffer: Buffer.from('monthly'),
    });

    await expect(page.getByRole('heading', { name: 'Sheets to import' })).toBeVisible();
    await expect(page.getByTestId('import-sheet-Statistiche')).toBeDisabled();
    await expect(page.getByText('No transaction columns: ignored')).toBeVisible();
    await expect(page.getByRole('columnheader', { name: 'Sheet' })).toBeVisible();
    const confirm = page.getByTestId('import-confirm');
    await expect(confirm).toHaveText('Import 3 transactions');

    await page.getByTestId('import-sheet-Proiezioni 2027').uncheck();
    await expect(confirm).toHaveText('Import 2 transactions');
    await expect(page.getByRole('cell', { name: 'Proiezioni 2027' })).toHaveCount(0);
    expect(api.uploads.at(-1)?.options).toEqual({ sheets: ['Novembre 2026', 'Dicembre 2026'] });

    await page.getByRole('button', { name: 'Select none' }).click();
    await expect(page.getByText('Select at least one sheet to import.')).toBeVisible();
    await expect(confirm).toHaveCount(0);

    await page.getByTestId('import-sheet-Dicembre 2026').check();
    await expect(confirm).toHaveText('Import 1 transaction');
    await confirm.click();
    await expect(page.getByText('Import completed')).toBeVisible();
    expect(api.uploads.at(-1)).toEqual({
      path: '/imports/transactions',
      options: { sheets: ['Dicembre 2026'], includePossibleDuplicates: false },
    });
  });

  test('unknown file categories can be mapped in bulk to existing or new categories', async ({
    page,
  }) => {
    const api = await installMockApi(page);
    await page.goto('/transactions?tab=import');

    await page.getByTestId('import-file-input').setInputFiles({
      name: 'history.xlsx',
      mimeType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
      buffer: Buffer.from('mapping'),
    });

    await expect(page.getByRole('heading', { name: 'Categories to match' })).toBeVisible();
    await expect(page.getByTestId('import-mapping-Restaurants')).toBeVisible();
    await expect(page.getByTestId('import-mapping-Pizza')).toBeVisible();

    // One click applies the suggestion for Restaurants → Leisure.
    await page.getByRole('button', { name: 'Use “Leisure”?' }).click();
    await expect(page.getByRole('cell', { name: /Leisure\s+from “Restaurants”/ })).toBeVisible();
    await expect(page.getByRole('combobox', { name: 'Category for “Restaurants”' })).toHaveValue(
      'cat:cat-fun',
    );

    // Bulk: both categories into a new one with a custom name.
    await page.getByTestId('import-mapping-all').check();
    await expect(page.getByText('2 selected')).toBeVisible();
    await page.getByTestId('import-bulk-target').selectOption('custom');
    await page.getByTestId('import-bulk-name').fill('Eating out');
    await page.getByTestId('import-bulk-apply').click();
    await expect(page.getByText('Eating out', { exact: true }).first()).toBeVisible();
    await expect(page.getByText('from “Pizza”')).toBeVisible();

    // Back to an existing category for Pizza only.
    await page
      .getByRole('combobox', { name: 'Category for “Pizza”' })
      .selectOption({ label: 'Groceries' });
    await expect(page.getByRole('cell', { name: /Groceries\s+from “Pizza”/ })).toBeVisible();

    await page.getByTestId('import-confirm').click();
    await expect(page.getByText('New categories: Eating out.')).toBeVisible();
    const importUpload = api.uploads.find((u) => u.path === '/imports/transactions');
    expect(importUpload?.options['categoryMappings']).toEqual([
      { source: 'Restaurants', newCategoryName: 'Eating out' },
      { source: 'Pizza', categoryId: 'cat-food' },
    ]);
  });

  test('rows with errors can be fixed or skipped in the app without uploading again', async ({
    page,
  }) => {
    const api = await installMockApi(page);
    await page.goto('/transactions?tab=import');
    const confirm = page.getByTestId('import-confirm');

    await page.getByTestId('import-file-input').setInputFiles({
      name: 'history.xlsx',
      mimeType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
      buffer: Buffer.from('bad rows'),
    });
    await expect(confirm).toHaveText('Fix the errors to import');

    const badRow = page.getByTestId('import-row-Movimenti-3');
    await badRow.getByTestId('import-row-edit').click();
    const form = page.getByRole('form', { name: 'Fix row 3' });
    await expect(form.getByTestId('import-edit-type')).toHaveValue('income');
    await expect(form.getByTestId('import-edit-category')).toHaveCount(0);
    await form.getByTestId('import-edit-date').fill('2024-01-28');
    await form.getByTestId('import-edit-amount').fill('1850.50');
    await form.getByTestId('import-edit-save').click();

    await expect(form).toHaveCount(0);
    await expect(page.getByText('Invalid date.')).toHaveCount(0);
    await expect(badRow.getByText('corrected')).toBeVisible();
    await expect(confirm).toHaveText('Import 2 transactions');
    expect(api.uploads.at(-1)?.options['rowCorrections']).toEqual([
      {
        sheet: 'Movimenti',
        rowNumber: 3,
        type: 'income',
        date: '2024-01-28',
        description: 'Old salary',
        amount: 1850.5,
        category: null,
        isOneShot: false,
      },
    ]);

    // Undo goes back to the file, then the row is skipped instead.
    await badRow.getByRole('button', { name: 'Undo fix' }).click();
    await expect(page.getByText('Invalid date.')).toBeVisible();
    await badRow.getByTestId('import-row-skip').click();
    await expect(page.getByText(/1 row skipped/)).toBeVisible();
    await expect(confirm).toHaveText('Import 1 transaction');

    await confirm.click();
    await expect(page.getByText('Import completed')).toBeVisible();
    expect(api.uploads.at(-1)).toEqual({
      path: '/imports/transactions',
      options: {
        sheets: ['Movimenti'],
        rowCorrections: [{ sheet: 'Movimenti', rowNumber: 3, skip: true }],
        includePossibleDuplicates: false,
      },
    });
  });

  test('rows without an amount are skipped automatically and can still be fixed', async ({
    page,
  }) => {
    await installMockApi(page);
    await page.goto('/transactions?tab=import');
    const confirm = page.getByTestId('import-confirm');

    await page.getByTestId('import-file-input').setInputFiles({
      name: 'history.xlsx',
      mimeType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
      buffer: Buffer.from('notes'),
    });

    await expect(confirm).toHaveText('Import 2 transactions');
    await expect(page.getByText(/1 row skipped/)).toBeVisible();
    await page.getByRole('button', { name: /Skipped/ }).click();
    const note = page.getByTestId('import-row-Movimenti-5');
    await expect(note.getByText('No amount: skipped automatically.')).toBeVisible();
    await expect(note.getByTestId('import-row-skip')).toHaveCount(0);

    await note.getByTestId('import-row-edit').click();
    const form = page.getByRole('form', { name: 'Fix row 5' });
    await form.getByTestId('import-edit-amount').fill('12');
    await form.getByTestId('import-edit-save').click();

    await expect(confirm).toHaveText('Import 3 transactions');
  });

  test('mobile layout has no horizontal overflow', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await installMockApi(page);
    for (const url of [
      '/',
      '/transactions',
      '/forecasts',
      '/categories',
      '/transactions?tab=import',
    ]) {
      await page.goto(url);
      await page.waitForLoadState('networkidle');
      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - window.innerWidth,
      );
      expect(overflow, `horizontal overflow on ${url}`).toBeLessThanOrEqual(0);
    }
  });
});
