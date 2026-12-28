import type { Page, Route } from '@playwright/test';

/**
 * Stateful in-memory fake of the MoneyTracker API, used to exercise the UI end-to-end
 * without a backend. Data is generated relative to the current month.
 */

interface Category {
  id: string;
  name: string;
  code: string;
  createdAt: string;
  modifiedAt: string;
}
interface Payment {
  id: string;
  description: string;
  paymentCategoryId: string;
  category: string;
  forecastOccurrenceId: string | null;
  forecastExpectedDate: string | null;
  amount: number;
  date: string;
  isOneShot: boolean;
}
interface Income {
  id: string;
  description: string;
  forecastOccurrenceId: string | null;
  forecastExpectedDate: string | null;
  amount: number;
  date: string;
}
interface Occurrence {
  id: string;
  forecastDefinitionId: string;
  description: string;
  amount: number;
  expectedDate: string;
  isIncome: boolean;
  paymentCategoryId: string | null;
  category: string | null;
}
interface Definition {
  id: string;
  forecastRecurrenceRuleTypeId: string;
  description: string;
  amount: number;
  recurrenceStart: string;
  recurrenceEnd: string | null;
  interval: number;
  paymentCategoryId?: string | null;
  category?: string | null;
}

export interface MockApiOptions {
  /** Delay applied to every response, to observe loading states. */
  latencyMs?: number;
  /** Start with no data at all (first-run experience). */
  empty?: boolean;
}

export interface MockApi {
  state: MockState;
  /** Every request received, as "METHOD /path?query". */
  requests: string[];
}

interface MockState {
  categories: Category[];
  payments: Payment[];
  incomes: Income[];
  occurrences: Occurrence[];
  expenseDefinitions: Definition[];
  incomeDefinitions: Definition[];
}

const pad = (n: number) => String(n).padStart(2, '0');
const isoDate = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
let idSeq = 1000;
const newId = () => `00000000-0000-0000-0000-${String(++idSeq).padStart(12, '0')}`;

const ruleTypes = [
  { id: 'rt-o', name: 'One Time', code: 'O' },
  { id: 'rt-d', name: 'Day', code: 'D' },
  { id: 'rt-w', name: 'Week', code: 'W' },
  { id: 'rt-m', name: 'Month', code: 'M' },
  { id: 'rt-y', name: 'Year', code: 'Y' },
];

function buildState(empty: boolean): MockState {
  if (empty) {
    return {
      categories: [],
      payments: [],
      incomes: [],
      occurrences: [],
      expenseDefinitions: [],
      incomeDefinitions: [],
    };
  }

  const now = new Date();
  const day = (d: number) => isoDate(new Date(now.getFullYear(), now.getMonth(), d));
  const created = isoDate(new Date(now.getFullYear(), 0, 10));

  const categories: Category[] = [
    { id: 'cat-food', name: 'Groceries', code: 'FOOD', createdAt: created, modifiedAt: created },
    { id: 'cat-home', name: 'Housing', code: 'HOME', createdAt: created, modifiedAt: created },
    { id: 'cat-fun', name: 'Leisure', code: 'FUN', createdAt: created, modifiedAt: created },
    { id: 'cat-move', name: 'Transport', code: 'MOVE', createdAt: created, modifiedAt: created },
  ];
  const cat = (id: string) => categories.find((c) => c.id === id)!.name;

  const payment = (
    description: string,
    categoryId: string,
    amount: number,
    date: string,
    isOneShot = true,
  ): Payment => ({
    id: newId(),
    description,
    paymentCategoryId: categoryId,
    category: cat(categoryId),
    forecastOccurrenceId: null,
    forecastExpectedDate: null,
    amount,
    date: `${date}T00:00:00`,
    isOneShot,
  });

  return {
    categories,
    payments: [
      payment('Esselunga', 'cat-food', 84.35, day(2)),
      payment('Rent December', 'cat-home', 950, day(1), false),
      payment('Cinema', 'cat-fun', 19.5, day(6)),
      payment('Train ticket Milano', 'cat-move', 12.9, day(9)),
      payment('Coop', 'cat-food', 46.1, day(12)),
      payment('Electricity bill', 'cat-home', 78.4, day(15), false),
      payment('Pizza with friends', 'cat-fun', 32, day(18)),
      {
        // Recorded from a forecast occurrence that was expected last month (always in the past).
        ...payment('Phone bill', 'cat-home', 15, day(3)),
        forecastOccurrenceId: 'occ-phone',
        forecastExpectedDate: isoDate(new Date(now.getFullYear(), now.getMonth() - 1, 28)),
      },
    ],
    incomes: [
      {
        id: newId(),
        description: 'Salary',
        forecastOccurrenceId: null,
        forecastExpectedDate: null,
        amount: 2450,
        date: `${day(10)}T00:00:00`,
      },
      {
        id: newId(),
        description: 'Refund Amazon',
        forecastOccurrenceId: null,
        forecastExpectedDate: null,
        amount: 39.99,
        date: `${day(14)}T00:00:00`,
      },
    ],
    occurrences: [
      {
        id: newId(),
        forecastDefinitionId: 'def-gym',
        description: 'Gym membership',
        amount: 45,
        expectedDate: day(27),
        isIncome: false,
        paymentCategoryId: 'cat-fun',
        category: 'Leisure',
      },
      {
        id: newId(),
        forecastDefinitionId: 'def-internet',
        description: 'Internet',
        amount: 29.9,
        expectedDate: day(28),
        isIncome: false,
        paymentCategoryId: 'cat-home',
        category: 'Housing',
      },
      {
        id: newId(),
        forecastDefinitionId: 'def-bonus',
        description: 'Year-end bonus',
        amount: 600,
        expectedDate: day(28),
        isIncome: true,
        paymentCategoryId: null,
        category: null,
      },
    ],
    expenseDefinitions: [
      {
        id: 'def-gym',
        forecastRecurrenceRuleTypeId: 'rt-m',
        description: 'Gym membership',
        amount: 45,
        recurrenceStart: `${created}T00:00:00`,
        recurrenceEnd: null,
        interval: 1,
        paymentCategoryId: 'cat-fun',
        category: 'Leisure',
      },
      {
        id: 'def-internet',
        forecastRecurrenceRuleTypeId: 'rt-m',
        description: 'Internet',
        amount: 29.9,
        recurrenceStart: `${created}T00:00:00`,
        recurrenceEnd: null,
        interval: 1,
        paymentCategoryId: 'cat-home',
        category: 'Housing',
      },
      {
        id: 'def-insurance',
        forecastRecurrenceRuleTypeId: 'rt-y',
        description: 'Car insurance',
        amount: 540,
        recurrenceStart: `${created}T00:00:00`,
        recurrenceEnd: null,
        interval: 1,
        paymentCategoryId: 'cat-move',
        category: 'Transport',
      },
    ],
    incomeDefinitions: [
      {
        id: 'def-bonus',
        forecastRecurrenceRuleTypeId: 'rt-o',
        description: 'Year-end bonus',
        amount: 600,
        recurrenceStart: `${day(28)}T00:00:00`,
        recurrenceEnd: null,
        interval: 1,
      },
      {
        id: 'def-salary',
        forecastRecurrenceRuleTypeId: 'rt-m',
        description: 'Salary',
        amount: 2450,
        recurrenceStart: `${created}T00:00:00`,
        recurrenceEnd: null,
        interval: 1,
      },
    ],
  };
}

const base64Url = (value: string) => Buffer.from(value).toString('base64url');
export const fakeJwt = () =>
  `${base64Url('{"alg":"HS256","typ":"JWT"}')}.${base64Url(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 3600, unique_name: 'demo' }))}.sig`;

/** Stores a valid-looking session so the auth guard lets the user in. */
export async function signIn(page: Page): Promise<void> {
  const token = fakeJwt();
  await page.addInitScript((t) => {
    localStorage.setItem('auth_token', t);
    localStorage.setItem('auth_refresh_token', 'refresh-token');
  }, token);
}

const inMonth = (date: string, month: string | null) => !month || date.slice(0, 7) === month;

function problem(route: Route, status: number, title: string, detail: string) {
  return route.fulfill({
    status,
    contentType: 'application/problem+json',
    body: JSON.stringify({ status, title, detail }),
  });
}

export async function installMockApi(page: Page, options: MockApiOptions = {}): Promise<MockApi> {
  const state = buildState(options.empty ?? false);
  const api: MockApi = { state, requests: [] };
  // Soft-deleted items, so that the "Undo" endpoints can bring them back.
  const trash = {
    payments: new Map<string, Payment>(),
    incomes: new Map<string, Income>(),
    occurrences: new Map<string, Occurrence>(),
    definitions: new Map<string, { definition: Definition; occurrences: Occurrence[] }>(),
  };

  await page.route('**/api/v1/**', async (route) => {
    if (options.latencyMs) await new Promise((r) => setTimeout(r, options.latencyMs));

    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname.replace(/^\/api\/v1/, '');
    const method = request.method();
    const month = url.searchParams.get('month');
    // Import endpoints send a binary Excel body, which is not JSON.
    const body = (() => {
      try {
        return request.postDataJSON?.() ?? null;
      } catch {
        return null;
      }
    })();
    const json = (data: unknown, status = 200) =>
      route.fulfill({ status, contentType: 'application/json', body: JSON.stringify(data) });
    const noContent = () => route.fulfill({ status: 204, body: '' });
    const segments = path.split('/').filter(Boolean);
    api.requests.push(`${method} ${path}${url.search}`);

    // ── auth ──
    if (path === '/auth/config') return json({ allowRegistration: false });
    if (path === '/auth/login') {
      if (body?.password === 'wrong')
        return problem(route, 401, 'Unauthorized', 'Invalid credentials.');
      return json({ token: fakeJwt(), refreshToken: 'refresh-token' });
    }
    if (path === '/auth/refresh')
      return json({ token: fakeJwt(), refreshToken: 'refresh-token-2' });
    if (path === '/auth/revoke') return noContent();

    // ── categories ──
    if (segments[0] === 'categories') {
      const id = segments[1];
      if (method === 'GET') return json(state.categories);
      if (method === 'POST') {
        if (state.categories.some((c) => c.code === body.code)) {
          return problem(
            route,
            409,
            'Conflict',
            `Category with code '${body.code}' already exists.`,
          );
        }
        const now = isoDate(new Date());
        const created = {
          id: newId(),
          name: body.name,
          code: body.code,
          createdAt: now,
          modifiedAt: now,
        };
        state.categories.push(created);
        return json(created.id, 201);
      }
      if (method === 'PUT') {
        const category = state.categories.find((c) => c.id === id)!;
        Object.assign(category, {
          name: body.name,
          code: body.code,
          modifiedAt: isoDate(new Date()),
        });
        return noContent();
      }
      if (method === 'DELETE') {
        if (
          state.payments.some((p) => p.paymentCategoryId === id) ||
          state.expenseDefinitions.some((d) => d.paymentCategoryId === id)
        ) {
          return problem(
            route,
            409,
            'Conflict',
            'Cannot delete a category that has associated payments (including deleted ones).',
          );
        }
        state.categories = state.categories.filter((c) => c.id !== id);
        return noContent();
      }
    }

    // ── payments ──
    if (segments[0] === 'payments') {
      const id = segments[1];
      if (method === 'POST' && segments[2] === 'restore') {
        const deleted = trash.payments.get(id);
        if (!deleted) return problem(route, 404, 'Not Found', 'Payment not found.');
        trash.payments.delete(id);
        state.payments.push(deleted);
        return noContent();
      }
      if (method === 'GET') {
        const items = state.payments.filter((p) => inMonth(p.date, month));
        return json({ items, totalItems: items.length, pageNumber: 1, pageSize: 100 });
      }
      if (method === 'POST') {
        const created: Payment = {
          id: newId(),
          description: body.description,
          paymentCategoryId: body.paymentCategoryId,
          category: state.categories.find((c) => c.id === body.paymentCategoryId)?.name ?? '',
          forecastOccurrenceId: body.forecastOccurrenceId ?? null,
          forecastExpectedDate: null,
          amount: Number(body.amount),
          date: `${String(body.date).slice(0, 10)}T00:00:00`,
          isOneShot: Boolean(body.isOneShot),
        };
        if (created.forecastOccurrenceId) {
          const occurrence = state.occurrences.find((o) => o.id === created.forecastOccurrenceId);
          created.forecastExpectedDate = occurrence?.expectedDate ?? null;
          state.occurrences = state.occurrences.filter(
            (o) => o.id !== created.forecastOccurrenceId,
          );
        }
        state.payments.push(created);
        return json(created.id, 201);
      }
      if (method === 'PUT') {
        const payment = state.payments.find((p) => p.id === id)!;
        Object.assign(payment, {
          description: body.description,
          paymentCategoryId: body.paymentCategoryId,
          category:
            state.categories.find((c) => c.id === body.paymentCategoryId)?.name ?? payment.category,
          amount: Number(body.amount),
          date: `${String(body.date).slice(0, 10)}T00:00:00`,
          isOneShot: Boolean(body.isOneShot),
        });
        return noContent();
      }
      if (method === 'DELETE') {
        const deleted = state.payments.find((p) => p.id === id);
        if (deleted) trash.payments.set(id, deleted);
        state.payments = state.payments.filter((p) => p.id !== id);
        return noContent();
      }
    }

    // ── incomes ──
    if (segments[0] === 'incomes') {
      const id = segments[1];
      if (method === 'POST' && segments[2] === 'restore') {
        const deleted = trash.incomes.get(id);
        if (!deleted) return problem(route, 404, 'Not Found', 'Income not found.');
        trash.incomes.delete(id);
        state.incomes.push(deleted);
        return noContent();
      }
      if (method === 'GET') {
        const items = state.incomes.filter((i) => inMonth(i.date, month));
        return json({ items, totalItems: items.length, pageNumber: 1, pageSize: 100 });
      }
      if (method === 'POST') {
        const created: Income = {
          id: newId(),
          description: body.description,
          forecastOccurrenceId: body.forecastOccurrenceId ?? null,
          forecastExpectedDate: null,
          amount: Number(body.amount),
          date: `${String(body.date).slice(0, 10)}T00:00:00`,
        };
        if (created.forecastOccurrenceId) {
          state.occurrences = state.occurrences.filter(
            (o) => o.id !== created.forecastOccurrenceId,
          );
        }
        state.incomes.push(created);
        return json(created.id, 201);
      }
      if (method === 'PUT') {
        const income = state.incomes.find((i) => i.id === id)!;
        Object.assign(income, {
          description: body.description,
          amount: Number(body.amount),
          date: `${String(body.date).slice(0, 10)}T00:00:00`,
        });
        return noContent();
      }
      if (method === 'DELETE') {
        const deleted = state.incomes.find((i) => i.id === id);
        if (deleted) trash.incomes.set(id, deleted);
        state.incomes = state.incomes.filter((i) => i.id !== id);
        return noContent();
      }
    }

    // ── forecasts ──
    if (path === '/forecast-recurrence-rule-types') return json(ruleTypes);

    for (const kind of ['expenses', 'incomes'] as const) {
      const isIncome = kind === 'incomes';
      if (segments[0] !== `forecast-${kind}`) continue;
      const definitions = isIncome ? state.incomeDefinitions : state.expenseDefinitions;

      if (segments[1] === 'occurrences') {
        if (method === 'DELETE') {
          const discarded = state.occurrences.find((o) => o.id === segments[2]);
          if (discarded) trash.occurrences.set(discarded.id, discarded);
          state.occurrences = state.occurrences.filter((o) => o.id !== segments[2]);
          return noContent();
        }
        if (method === 'POST' && segments[3] === 'reopen') {
          const discarded = trash.occurrences.get(segments[2]);
          if (!discarded) return problem(route, 404, 'Not Found', 'Occurrence not found.');
          trash.occurrences.delete(discarded.id);
          state.occurrences.push(discarded);
          return noContent();
        }
        return json(
          state.occurrences.filter(
            (o) => o.isIncome === isIncome && inMonth(o.expectedDate, month),
          ),
        );
      }

      if (segments[1] === 'definitions') {
        const id = segments[2];
        if (method === 'GET') return json(definitions);
        if (method === 'POST' && segments[3] === 'restore') {
          const deleted = trash.definitions.get(id);
          if (!deleted) return problem(route, 404, 'Not Found', 'Forecast not found.');
          trash.definitions.delete(id);
          definitions.push(deleted.definition);
          state.occurrences.push(...deleted.occurrences);
          return noContent();
        }
        const categoryName = body?.paymentCategoryId
          ? (state.categories.find((c) => c.id === body.paymentCategoryId)?.name ?? null)
          : null;
        if (method === 'POST') {
          definitions.push({
            id: newId(),
            ...body,
            recurrenceEnd: body.recurrenceEnd || null,
            category: categoryName,
          });
          return json('new-id', 201);
        }
        if (method === 'PUT') {
          Object.assign(
            definitions.find((d) => d.id === id)!,
            {
              ...body,
              recurrenceEnd: body.recurrenceEnd || null,
              category: categoryName,
            },
          );
          return noContent();
        }
        if (method === 'DELETE') {
          const [removed] = definitions.splice(
            definitions.findIndex((d) => d.id === id),
            1,
          );
          trash.definitions.set(id, {
            definition: removed,
            occurrences: state.occurrences.filter((o) => o.forecastDefinitionId === id),
          });
          state.occurrences = state.occurrences.filter((o) => o.forecastDefinitionId !== id);
          return noContent();
        }
      }

      // rows (upcoming items), optionally limited to [startDate, endDate]
      const startDate = url.searchParams.get('startDate');
      const endDate = url.searchParams.get('endDate');
      return json(
        state.occurrences
          .filter((o) => o.isIncome === isIncome)
          .filter((o) => !startDate || o.expectedDate.slice(0, 10) >= startDate)
          .filter((o) => !endDate || o.expectedDate.slice(0, 10) <= endDate)
          .map((o) => ({
            id: o.id,
            forecastDefinitionId: o.forecastDefinitionId,
            description: o.description,
            amount: o.amount,
            date: o.expectedDate,
            paymentCategoryId: o.paymentCategoryId,
            category: o.category,
          })),
      );
    }

    // ── imports ──
    // The uploaded "file" is plain text in tests: containing "bad" makes the preview report an invalid row.
    if (segments[0] === 'imports') {
      if (method === 'GET' && segments[2] === 'template') {
        return route.fulfill({
          status: 200,
          contentType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
          body: 'template',
        });
      }

      const uploaded = request.postDataBuffer()?.toString() ?? '';
      const hasErrors = uploaded.includes('bad');
      // Containing "monthly" simulates a workbook with one tab per month plus a notes tab.
      const monthly = uploaded.includes('monthly');
      if (method === 'POST' && segments[2] === 'preview') {
        return json({
          fileErrors: [],
          rows: [
            {
              sheet: monthly ? 'Novembre 2026' : 'Movimenti',
              rowNumber: 2,
              type: 'expense',
              date: '2024-01-15',
              description: 'Old groceries',
              amount: 54.3,
              category: 'Restaurants',
              isNewCategory: true,
              isOneShot: false,
              status: 'valid',
              errors: [],
            },
            {
              sheet: monthly ? 'Dicembre 2026' : 'Movimenti',
              rowNumber: monthly ? 2 : 3,
              type: 'income',
              date: '2024-01-27',
              description: 'Old salary',
              amount: 1850,
              category: null,
              isNewCategory: false,
              isOneShot: false,
              status: hasErrors ? 'invalid' : 'valid',
              errors: hasErrors ? ['Invalid date.'] : [],
            },
          ],
          newCategories: ['Restaurants'],
          sheets: monthly
            ? [
                { name: 'Novembre 2026', rowCount: 1 },
                { name: 'Dicembre 2026', rowCount: 1 },
              ]
            : [{ name: 'Movimenti', rowCount: 2 }],
          skippedSheets: monthly ? ['Note'] : [],
          totalRows: 2,
          validCount: hasErrors ? 1 : 2,
          invalidCount: hasErrors ? 1 : 0,
          alreadyImportedCount: 0,
          possibleDuplicateCount: 0,
          expenseCount: 1,
          incomeCount: hasErrors ? 0 : 1,
          expenseTotal: 54.3,
          incomeTotal: hasErrors ? 0 : 1850,
          fromDate: '2024-01-15',
          toDate: '2024-01-27',
        });
      }
      if (method === 'POST' && segments.length === 2) {
        return json({
          importedExpenses: 1,
          importedIncomes: 1,
          skippedAlreadyImported: 0,
          skippedPossibleDuplicates: 0,
          createdCategories: ['Restaurants'],
        });
      }
    }

    return problem(route, 404, 'Not Found', `No mock for ${method} ${path}`);
  });

  return api;
}
