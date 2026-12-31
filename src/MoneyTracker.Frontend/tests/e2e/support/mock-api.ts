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
  /** Import uploads: path and the `options` part of the multipart form. */
  uploads: { path: string; options: Record<string, unknown> }[];
}

interface Account {
  id: string;
  name: string;
  accountTypeId: string;
  accountTypeCode: string;
  balance: number;
  investedAmount: number | null;
  balanceDate: string;
  isLiability: boolean;
}

const accountTypes = [
  {
    id: 'at-chk',
    name: 'Checking account',
    code: 'CHK',
    isLiability: false,
    allowsNegativeBalance: true,
    isInvestment: false,
  },
  {
    id: 'at-card',
    name: 'Credit card',
    code: 'CARD',
    isLiability: true,
    allowsNegativeBalance: false,
    isInvestment: false,
  },
  {
    id: 'at-cash',
    name: 'Cash',
    code: 'CASH',
    isLiability: false,
    allowsNegativeBalance: false,
    isInvestment: false,
  },
  {
    id: 'at-inv',
    name: 'Investments',
    code: 'INV',
    isLiability: false,
    allowsNegativeBalance: false,
    isInvestment: true,
  },
];

interface Receivable {
  id: string;
  description: string;
  counterparty: string;
  amount: number;
  startDate: string;
  expectedCloseDate: string | null;
  closedDate: string | null;
}

interface Budget {
  id: string;
  name: string;
  monthlyAmount: number;
  categoryIds: string[];
}

interface AmazonCharge {
  id: string;
  orderNumber: string;
  chargeDate: string;
  amount: number;
  paymentMethod: string | null;
  items: { title: string; quantity: number; price: number | null }[];
  paymentId: string | null;
  ignored: boolean;
}

interface Benchmark {
  year: number;
  targetDate: string;
  savedOn: string;
  referenceDate: string | null;
  startingBalance: number;
  openReceivables: number;
  investments: number;
  investmentValuation: 'market' | 'invested';
  recordedIncome: number;
  recordedExpenses: number;
  pendingIncome: number;
  pendingExpenses: number;
  budgetReserve: number;
  projectedBalance: number;
}

interface MockState {
  amazonCharges: AmazonCharge[];
  benchmarks: Benchmark[];
  accounts: Account[];
  receivables: Receivable[];
  budgets: Budget[];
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
      amazonCharges: [],
      benchmarks: [],
      accounts: [],
      receivables: [],
      budgets: [],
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

  const account = (
    name: string,
    typeId: string,
    balance: number,
    investedAmount: number | null = null,
  ): Account => {
    const type = accountTypes.find((t) => t.id === typeId)!;
    return {
      id: newId(),
      name,
      accountTypeId: typeId,
      accountTypeCode: type.code,
      balance,
      investedAmount,
      balanceDate: day(1),
      isLiability: type.isLiability,
    };
  };

  return {
    amazonCharges: [],
    benchmarks: [],
    accounts: [
      account('Main bank', 'at-chk', 3250),
      account('Visa', 'at-card', 420),
      account('Wallet', 'at-cash', 80),
      account('ETF portfolio', 'at-inv', 12400, 11000),
    ],
    receivables: [
      {
        id: newId(),
        description: 'Concert tickets',
        counterparty: 'Marco',
        amount: 200,
        startDate: day(1),
        expectedCloseDate: isoDate(new Date(now.getFullYear(), now.getMonth() + 1, 0)),
        closedDate: null,
      },
    ],
    budgets: [],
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
  const api: MockApi = { state, requests: [], uploads: [] };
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

    // ── accounts ──
    if (segments[0] === 'account-types') return json(accountTypes);
    if (segments[0] === 'accounts') {
      const id = segments[1];
      const projectionDate = url.searchParams.get('date');
      const investmentValuation =
        url.searchParams.get('investments') === 'invested'
          ? ('invested' as const)
          : ('market' as const);
      // Same rules as the API projection (see GetBalanceProjectionQueryHandler).
      const projectionAt = (endDate: string, investmentValuation: 'market' | 'invested') => {
        const included = state.accounts.filter((a) => a.accountTypeCode !== 'INV');
        if (!included.length)
          return {
            endDate,
            referenceDate: null,
            oldestBalanceDate: null,
            accountCount: 0,
            startingBalance: 0,
            recordedIncome: 0,
            recordedExpenses: 0,
            pendingIncome: 0,
            pendingExpenses: 0,
            openReceivables: 0,
            investments: 0,
            investmentValuation: investmentValuation,
            budgetReserve: 0,
            budgets: [],
            projectedBalance: null,
            endsBeforeReference: false,
            exceedsForecastWindow: false,
          };
        const referenceDate = included
          .map((a) => a.balanceDate)
          .sort()
          .at(-1)!;
        const after = (date: string) =>
          date.slice(0, 10) > referenceDate && date.slice(0, 10) <= endDate;
        const total = (items: { amount: number }[]) => items.reduce((t, i) => t + i.amount, 0);
        const startingBalance = total(
          included.map((a) => ({ amount: a.isLiability ? -a.balance : a.balance })),
        );
        const investments = total(
          state.accounts
            .filter((a) => a.accountTypeCode === 'INV')
            .map((a) => ({
              amount:
                investmentValuation === 'invested' ? (a.investedAmount ?? a.balance) : a.balance,
            })),
        );
        const recordedIncome = total(state.incomes.filter((i) => after(i.date)));
        const recordedExpenses = total(state.payments.filter((p) => after(p.date)));
        const pending = state.occurrences.filter((o) => after(o.expectedDate));
        const pendingIncome = total(pending.filter((o) => o.isIncome));
        const pendingExpenses = total(pending.filter((o) => !o.isIncome));
        const openReceivables = total(
          state.receivables.filter((r) => !r.closedDate && r.startDate <= endDate),
        );
        // Same rule as the API: per month, the budget minus the payments of its categories (whole month)
        // not registered from a forecast, never below zero; forecasts are on top, never eroding it.
        // Budgets always run to the end of the month.
        const budgets = state.budgets.map((b) => {
          const inBudget = (categoryId: string | null) =>
            !!categoryId && b.categoryIds.includes(categoryId);
          let budgeted = 0;
          let consumed = 0;
          let reserve = 0;
          const first = new Date(`${referenceDate}T00:00:00`);
          first.setDate(first.getDate() + 1);
          for (
            let cursor = new Date(first.getFullYear(), first.getMonth(), 1);
            isoDate(cursor) <= endDate;
            cursor = new Date(cursor.getFullYear(), cursor.getMonth() + 1, 1)
          ) {
            const monthStart = isoDate(cursor);
            const monthEnd = isoDate(new Date(cursor.getFullYear(), cursor.getMonth() + 1, 0));
            const periodEnd = monthEnd < endDate ? monthEnd : endDate;
            const share = b.monthlyAmount;
            const inMonth = (date: string) =>
              date.slice(0, 10) >= monthStart && date.slice(0, 10) <= periodEnd;
            const monthConsumed = total(
              state.payments.filter(
                (p) => !p.forecastOccurrenceId && inBudget(p.paymentCategoryId) && inMonth(p.date),
              ),
            );
            budgeted += share;
            consumed += monthConsumed;
            reserve += Math.max(0, share - monthConsumed);
          }
          return { budgetId: b.id, name: b.name, budgeted, consumed, reserve };
        });
        const budgetReserve = total(budgets.map((b) => ({ amount: b.reserve })));
        return {
          endDate,
          referenceDate,
          oldestBalanceDate: included.map((a) => a.balanceDate).sort()[0],
          accountCount: included.length,
          startingBalance,
          recordedIncome,
          recordedExpenses,
          pendingIncome,
          pendingExpenses,
          openReceivables,
          investments,
          investmentValuation,
          budgetReserve,
          budgets,
          projectedBalance:
            startingBalance +
            openReceivables +
            investments +
            recordedIncome -
            recordedExpenses +
            pendingIncome -
            pendingExpenses -
            budgetReserve,
          endsBeforeReference: endDate < referenceDate,
          exceedsForecastWindow: false,
        };
      };
      if (id === 'projection' && segments[2] === 'benchmarks') {
        const year = segments[3] ? Number(segments[3]) : null;
        if (method === 'GET') return json([...state.benchmarks].sort((x, y) => y.year - x.year));
        if (method === 'DELETE' && year) {
          state.benchmarks = state.benchmarks.filter((b) => b.year !== year);
          return noContent();
        }
        if (method === 'POST') {
          const now = new Date();
          const targetYear = now.getMonth() === 11 ? now.getFullYear() + 1 : now.getFullYear();
          const targetDate = `${targetYear}-12-31`;
          const p = projectionAt(targetDate, investmentValuation);
          if (p.projectedBalance == null)
            return problem(
              route,
              400,
              'Bad request',
              'Enter the balances of your accounts before saving a year target.',
            );
          const saved: Benchmark = {
            year: targetYear,
            targetDate,
            savedOn: isoDate(now),
            referenceDate: p.referenceDate,
            startingBalance: p.startingBalance,
            openReceivables: p.openReceivables,
            investments: p.investments,
            investmentValuation,
            recordedIncome: p.recordedIncome,
            recordedExpenses: p.recordedExpenses,
            pendingIncome: p.pendingIncome,
            pendingExpenses: p.pendingExpenses,
            budgetReserve: p.budgetReserve,
            projectedBalance: p.projectedBalance,
          };
          state.benchmarks = [...state.benchmarks.filter((b) => b.year !== targetYear), saved];
          return json(saved);
        }
      }
      if (id === 'projection' && (month || projectionDate)) {
        const [year, monthNumber] = (month ?? '').split('-').map(Number);
        return json(
          projectionAt(
            projectionDate ?? isoDate(new Date(year, monthNumber, 0)),
            investmentValuation,
          ),
        );
      }
      if (method === 'GET') return json(state.accounts);
      const toAccount = (accountId: string): Account => {
        const type = accountTypes.find((t) => t.id === body.accountTypeId)!;
        return {
          id: accountId,
          name: body.name,
          accountTypeId: type.id,
          accountTypeCode: type.code,
          balance: Number(body.balance),
          investedAmount: type.isInvestment ? body.investedAmount : null,
          balanceDate: body.balanceDate,
          isLiability: type.isLiability,
        };
      };
      if (method === 'POST' && !id) {
        const created = toAccount(newId());
        state.accounts.push(created);
        return json(created.id, 201);
      }
      if (method === 'PUT' && id) {
        state.accounts = state.accounts.map((a) => (a.id === id ? toAccount(id) : a));
        return noContent();
      }
      if (method === 'DELETE' && id) {
        state.accounts = state.accounts.filter((a) => a.id !== id);
        return noContent();
      }
    }

    // ── receivables ──
    if (segments[0] === 'receivables') {
      const id = segments[1];
      const action = segments[2];
      if (method === 'GET') return json(state.receivables);
      if (method === 'POST' && !id) {
        const created: Receivable = { id: newId(), ...body, closedDate: null };
        state.receivables.push(created);
        return json(created.id, 201);
      }
      const receivable = state.receivables.find((r) => r.id === id);
      if (!receivable) return problem(route, 404, 'Not Found', 'Receivable not found.');
      if (method === 'PUT') {
        Object.assign(receivable, body);
        return noContent();
      }
      if (action === 'close') {
        receivable.closedDate = body.closedDate;
        return noContent();
      }
      if (action === 'reopen') {
        receivable.closedDate = null;
        return noContent();
      }
      if (method === 'DELETE') {
        state.receivables = state.receivables.filter((r) => r.id !== id);
        return noContent();
      }
    }

    // ── budgets ──
    if (segments[0] === 'budgets') {
      const id = segments[1];
      const action = segments[2];
      const now = new Date();
      const monthStart = isoDate(new Date(now.getFullYear(), now.getMonth(), 1));
      const monthEnd = isoDate(new Date(now.getFullYear(), now.getMonth() + 1, 0));
      const sumOf = (items: { amount: number }[]) => items.reduce((t, i) => t + i.amount, 0);
      if (method === 'GET') {
        return json(
          [...state.budgets]
            .sort((a, b) => a.name.localeCompare(b.name))
            .map((b) => {
              const spent = sumOf(
                state.payments.filter(
                  (p) =>
                    b.categoryIds.includes(p.paymentCategoryId) &&
                    !p.forecastOccurrenceId &&
                    p.date.slice(0, 10) >= monthStart &&
                    p.date.slice(0, 10) <= monthEnd,
                ),
              );
              return {
                id: b.id,
                name: b.name,
                monthlyAmount: b.monthlyAmount,
                categories: state.categories
                  .filter((c) => b.categoryIds.includes(c.id))
                  .map((c) => ({ id: c.id, name: c.name }))
                  .sort((x, y) => x.name.localeCompare(y.name)),
                month: monthStart,
                spent,
                remaining: b.monthlyAmount - spent,
              };
            }),
        );
      }
      const taken = (categoryIds: string[], budgetId?: string) =>
        state.budgets.some(
          (b) => b.id !== budgetId && b.categoryIds.some((c) => categoryIds.includes(c)),
        );
      if (method === 'POST' && !id) {
        if (taken(body.categoryIds))
          return problem(route, 409, 'Conflict', 'Categories already in another budget.');
        const created: Budget = {
          id: newId(),
          name: body.name,
          monthlyAmount: Number(body.monthlyAmount),
          categoryIds: body.categoryIds,
        };
        state.budgets.push(created);
        return json(created.id, 201);
      }
      const budget = state.budgets.find((b) => b.id === id);
      if (!budget) return problem(route, 404, 'Not Found', 'Budget not found.');
      if (method === 'PUT') {
        if (taken(body.categoryIds, id))
          return problem(route, 409, 'Conflict', 'Categories already in another budget.');
        Object.assign(budget, {
          name: body.name,
          monthlyAmount: Number(body.monthlyAmount),
          categoryIds: body.categoryIds,
        });
        return noContent();
      }
      if (method === 'DELETE') {
        state.budgets = state.budgets.filter((b) => b.id !== id);
        return noContent();
      }
      if (action === 'restore') return noContent();
    }

    // ── amazon reconciliation (simplified: same rules, no validation) ──
    if (segments[0] === 'amazon') {
      const dayNumber = (d: string) => Date.parse(`${d.slice(0, 10)}T00:00:00Z`) / 86_400_000;
      const linked = () => new Set(state.amazonCharges.map((c) => c.paymentId).filter(Boolean));
      const pending = () => state.amazonCharges.filter((c) => !c.ignored && !c.paymentId);
      if (path === '/amazon/import') {
        let imported = 0;
        let alreadyPresent = 0;
        const charges = body.charges as {
          orderNumber: string;
          date: string;
          amount: number;
          paymentMethod?: string;
        }[];
        const items = new Map<string, AmazonCharge['items']>(
          (
            body.orders as { orderNumber: string; items: { title: string; price?: number }[] }[]
          ).map((o) => [
            o.orderNumber,
            o.items.map((i) => ({ title: i.title, quantity: 1, price: i.price ?? null })),
          ]),
        );
        for (const c of charges.filter((x) => x.amount > 0)) {
          const exists = state.amazonCharges.some(
            (x) =>
              x.orderNumber === c.orderNumber && x.chargeDate === c.date && x.amount === c.amount,
          );
          if (exists) {
            alreadyPresent++;
            continue;
          }
          imported++;
          state.amazonCharges.push({
            id: newId(),
            orderNumber: c.orderNumber,
            chargeDate: c.date,
            amount: c.amount,
            paymentMethod: c.paymentMethod ?? null,
            items: items.get(c.orderNumber) ?? [],
            paymentId: null,
            ignored: false,
          });
        }
        return json({
          imported,
          alreadyPresent,
          refundsSkipped: charges.filter((x) => x.amount <= 0).length,
          pending: pending().length,
        });
      }
      if (path === '/amazon/reconciliation' && method === 'GET') {
        const charges = pending();
        const taken = linked();
        const payments = charges.length
          ? state.payments
              .filter((p) => /amazon|amzn/i.test(p.description) && !taken.has(p.id))
              .sort((a, b) => a.date.localeCompare(b.date))
          : [];
        const used = new Set<string>();
        const matches = charges.flatMap((c) => {
          const candidates = payments.filter((p) => {
            const days = dayNumber(p.date) - dayNumber(c.chargeDate);
            return p.amount === c.amount && days >= -3 && days <= 7 && !used.has(p.id);
          });
          if (!candidates.length) return [];
          used.add(candidates[0].id);
          return [
            { chargeId: c.id, paymentId: candidates[0].id, isUncertain: candidates.length > 1 },
          ];
        });
        return json({
          charges: charges.map((c) => ({
            id: c.id,
            orderNumber: c.orderNumber,
            chargeDate: c.chargeDate,
            amount: c.amount,
            paymentMethod: c.paymentMethod,
            items: c.items,
            suggestedCategoryId: null,
          })),
          payments: payments.map((p) => ({
            id: p.id,
            description: p.description,
            date: p.date.slice(0, 10),
            amount: p.amount,
            paymentCategoryId: p.paymentCategoryId,
            category: p.category,
          })),
          matches,
        });
      }
      if (path === '/amazon/reconciliation' && method === 'POST') {
        const undo = {
          payments: [] as unknown[],
          linkedChargeIds: [] as string[],
          ignoredChargeIds: [] as string[],
        };
        let categoriesChanged = 0;
        for (const a of body.assignments as {
          paymentId: string;
          chargeId: string | null;
          categoryId: string | null;
        }[]) {
          const payment = state.payments.find((p) => p.id === a.paymentId)!;
          undo.payments.push({
            paymentId: payment.id,
            paymentCategoryId: payment.paymentCategoryId,
            description: payment.description,
          });
          if (a.categoryId && a.categoryId !== payment.paymentCategoryId) {
            payment.paymentCategoryId = a.categoryId;
            payment.category = state.categories.find((c) => c.id === a.categoryId)!.name;
            categoriesChanged++;
          }
          const charge = state.amazonCharges.find((c) => c.id === a.chargeId);
          if (charge) {
            charge.paymentId = payment.id;
            undo.linkedChargeIds.push(charge.id);
            if (body.updateDescriptions && charge.items.length)
              payment.description = `Amazon - ${charge.items[0].title}${charge.items.length > 1 ? ` (+${charge.items.length - 1})` : ''}`;
          }
        }
        for (const id of body.ignoredChargeIds as string[]) {
          state.amazonCharges.find((c) => c.id === id)!.ignored = true;
          undo.ignoredChargeIds.push(id);
        }
        return json({
          linked: undo.linkedChargeIds.length,
          categoriesChanged,
          ignored: undo.ignoredChargeIds.length,
          undo,
        });
      }
      if (path === '/amazon/reconciliation/undo') {
        for (const snapshot of body.payments as {
          paymentId: string;
          paymentCategoryId: string;
          description: string;
        }[]) {
          const payment = state.payments.find((p) => p.id === snapshot.paymentId);
          if (!payment) continue;
          payment.paymentCategoryId = snapshot.paymentCategoryId;
          payment.category =
            state.categories.find((c) => c.id === snapshot.paymentCategoryId)?.name ??
            payment.category;
          payment.description = snapshot.description;
        }
        for (const charge of state.amazonCharges) {
          if ((body.linkedChargeIds as string[]).includes(charge.id)) charge.paymentId = null;
          if ((body.ignoredChargeIds as string[]).includes(charge.id)) charge.ignored = false;
        }
        return noContent();
      }
    }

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
      // Containing "monthly" simulates a workbook with one tab per month, a projections tab with the
      // same columns and a statistics tab. The repeatable `sheets` query parameter selects tabs.
      const monthly = uploaded.includes('monthly');
      // Containing "mapping" adds a second unknown expense category, to exercise bulk mapping.
      const withPizza = uploaded.includes('mapping');
      // Containing "notes" adds a row without an amount, which the server skips automatically.
      const withNote = uploaded.includes('notes');
      // The form has a `file` part and an optional `options` JSON part.
      type Mapping = {
        source: string;
        categoryId?: string | null;
        newCategoryName?: string | null;
      };
      type Correction = Record<string, unknown> & {
        sheet: string;
        rowNumber: number;
        skip?: boolean;
      };
      type Options = {
        sheets?: string[];
        categoryMappings?: Mapping[];
        rowCorrections?: Correction[];
        includePossibleDuplicates?: boolean;
      };
      let options: Options = {};
      const optionsPart = /name="options"\r\n\r\n([\s\S]*?)\r\n--/.exec(uploaded)?.[1];
      try {
        options = optionsPart ? (JSON.parse(optionsPart) as Options) : {};
      } catch {
        return problem(route, 400, 'Bad Request', 'The import options are not valid.');
      }
      if (method === 'POST') api.uploads.push({ path, options });
      // `categoryMappings` redirects file categories to existing (categoryId) or new ones.
      const mappings = options.categoryMappings ?? [];
      const corrections = options.rowCorrections ?? [];
      const resolve = (source: string) => {
        const mapping = mappings.find((m) => m.source === source);
        const existing = mapping?.categoryId
          ? state.categories.find((c) => c.id === mapping.categoryId)
          : undefined;
        if (existing) return { category: existing.name, sourceCategory: source, isNew: false };
        if (mapping?.newCategoryName)
          return { category: mapping.newCategoryName, sourceCategory: source, isNew: true };
        return { category: source, sourceCategory: null, isNew: true };
      };
      if (method === 'POST' && segments[2] === 'preview') {
        const selection = options.sheets ?? [];
        const isIncluded = (name: string) => selection.length === 0 || selection.includes(name);
        const row = (sheet: string, rowNumber: number, overrides: Record<string, unknown>) => ({
          sheet,
          rowNumber,
          type: 'expense',
          date: '2024-01-15',
          description: 'Old groceries',
          amount: 54.3,
          category: 'Restaurants',
          isNewCategory: true,
          isOneShot: false,
          status: 'valid',
          skipReason: null as string | null,
          errors: [] as string[],
          ...overrides,
        });
        const income = {
          type: 'income',
          date: '2024-01-27',
          description: 'Old salary',
          amount: 1850,
          category: null,
          isNewCategory: false,
          status: hasErrors ? 'invalid' : 'valid',
          errors: hasErrors ? ['Invalid date.'] : [],
        };
        const allRows = monthly
          ? [
              row('Novembre 2026', 2, {}),
              row('Dicembre 2026', 2, income),
              row('Proiezioni 2027', 2, {
                ...income,
                description: 'Future salary',
                status: 'valid',
                errors: [],
              }),
            ]
          : [row('Movimenti', 2, {}), row('Movimenti', 3, income)];
        if (withNote) {
          allRows.push(
            row('Movimenti', 5, {
              description: 'Da definire',
              amount: null,
              status: 'skipped',
              skipReason: 'No amount: skipped automatically.',
            }),
          );
        }
        if (withPizza) {
          allRows.push(
            row('Movimenti', 4, { description: 'Pizza night', amount: 30, category: 'Pizza' }),
          );
        }
        const rows = allRows
          .filter((r) => isIncluded(r.sheet))
          .map((r) => {
            // Corrections replace the values (and clear the errors); `skip` leaves the row out.
            const correction = corrections.find(
              (c) => c.sheet === r.sheet && c.rowNumber === r.rowNumber,
            );
            if (correction?.skip)
              return { ...r, status: 'skipped', skipReason: null, isCorrected: false };
            if (correction) {
              const { sheet: _sheet, rowNumber: _row, skip: _skip, ...values } = correction;
              return {
                ...r,
                ...values,
                status: 'valid',
                skipReason: null,
                errors: [] as string[],
                isCorrected: true,
              };
            }
            return { ...r, isCorrected: false };
          })
          .map((r) => {
            if (r.type !== 'expense' || r.status === 'skipped')
              return { ...r, sourceCategory: null };
            const resolved = resolve(r.category as string);
            return {
              ...r,
              category: resolved.category,
              sourceCategory: resolved.sourceCategory,
              isNewCategory: resolved.isNew,
            };
          });
        const fileCategories = [
          ...new Set(
            rows
              .filter((r) => r.type === 'expense' && r.status !== 'skipped')
              .map((r) => r.sourceCategory ?? r.category),
          ),
        ] as string[];
        const unmatchedCategories = fileCategories.map((name) => {
          const mapping = mappings.find((m) => m.source === name);
          const suggestion =
            name === 'Restaurants' ? state.categories.find((c) => c.id === 'cat-fun') : undefined;
          return {
            name,
            rowCount: rows.filter((r) => (r.sourceCategory ?? r.category) === name).length,
            suggestedCategoryId: suggestion?.id ?? null,
            suggestedCategoryName: suggestion?.name ?? null,
            mappedCategoryId: mapping?.categoryId ?? null,
            newCategoryName: mapping?.categoryId ? null : (mapping?.newCategoryName ?? name),
          };
        });
        const readable = monthly
          ? ['Novembre 2026', 'Dicembre 2026', 'Proiezioni 2027']
          : ['Movimenti'];
        const valid = rows.filter((r) => r.status === 'valid');
        const sum = (type: string) =>
          valid
            .filter((r) => r.type === type)
            .reduce((total, r) => total + (r.amount as number), 0);
        return json({
          fileErrors: rows.length ? [] : ['Select at least one sheet to import.'],
          rows,
          newCategories: [
            ...new Set(rows.filter((r) => r.isNewCategory).map((r) => r.category as string)),
          ],
          unmatchedCategories,
          sheets: [
            ...readable.map((name) => ({
              name,
              status: isIncluded(name) ? 'included' : 'excluded',
              rowCount: allRows.filter((r) => r.sheet === name).length,
              problem: null,
            })),
            ...(monthly
              ? [{ name: 'Statistiche', status: 'noTransactions', rowCount: 0, problem: null }]
              : []),
          ],
          totalRows: rows.length,
          validCount: valid.length,
          invalidCount: rows.filter((r) => r.status === 'invalid').length,
          skippedCount: rows.filter((r) => r.status === 'skipped').length,
          alreadyImportedCount: 0,
          possibleDuplicateCount: 0,
          expenseCount: valid.filter((r) => r.type === 'expense').length,
          incomeCount: valid.filter((r) => r.type === 'income').length,
          expenseTotal: sum('expense'),
          incomeTotal: sum('income'),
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
          skippedByUser: corrections.filter((c) => c.skip).length,
          createdCategories: [
            ...new Set(
              ['Restaurants', ...(withPizza ? ['Pizza'] : [])]
                .map(resolve)
                .filter((r) => r.isNew)
                .map((r) => r.category),
            ),
          ],
        });
      }
    }

    return problem(route, 404, 'Not Found', `No mock for ${method} ${path}`);
  });

  return api;
}
