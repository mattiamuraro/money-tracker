import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { AMAZON_BOOKMARKLET_SOURCE, amazonBookmarkletHref } from './amazon-bookmarklet';
import { parseAmazonExport } from './amazon.models';

/**
 * Runs the bookmarklet against a page shaped like the amazon.it Transactions page. The real
 * markup may differ: this checks the reading logic, the stop date, the order fetch and the output.
 */
type Fn = (...args: unknown[]) => Promise<void>;
const run = (globals: Record<string, unknown>) => {
  const names = Object.keys(globals);
  const fn = new Function(
    ...names,
    `return ${AMAZON_BOOKMARKLET_SOURCE.replace(/;\s*$/, '')}`,
  ) as Fn;
  return fn(...names.map((n) => globals[n]));
};

const transactionsPage = `
  <div class="apx-transactions">
    <div class="date">15 dicembre 2026</div>
    <div class="line">
      <span>Visa ****1234</span><span>-23,40 €</span>
      <a href="/gp/css/summary/edit.html?orderID=402-1111111-1111111">Ordine n. 402-1111111-1111111</a>
    </div>
    <div class="line">
      <span>Visa ****1234</span><span>+5,00 €</span>
      <a href="/gp/css/summary/edit.html?orderID=402-2222222-2222222">Ordine n. 402-2222222-2222222</a>
    </div>
    <div class="date">28 novembre 2026</div>
    <div class="line">
      <span>Mastercard ****9999</span><span>-1.234,56 €</span>
      <a href="/gp/css/summary/edit.html?orderID=402-3333333-3333333">Ordine n. 402-3333333-3333333</a>
    </div>
  </div>`;

const orderPage = (title: string) => `
  <div data-component="purchasedItems"><div class="a-fixed-left-grid">
    <div data-component="itemTitle"><a href="/dp/B000">${title}</a></div>
    <div data-component="unitPrice"><span class="a-offscreen">23,40 €</span></div>
    <a href="/dp/B000">Acquista di nuovo</a>
  </div></div>`;

describe('Amazon bookmarklet', () => {
  beforeEach(() => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    Object.defineProperty(HTMLElement.prototype, 'innerText', {
      configurable: true,
      get() {
        return this.textContent;
      },
    });
    document.body.innerHTML = transactionsPage;
    sessionStorage.clear();
  });

  afterEach(() => {
    vi.useRealTimers();
    document.body.innerHTML = '';
  });

  it('is valid JavaScript and fits a bookmark', () => {
    expect(() => new Function(AMAZON_BOOKMARKLET_SOURCE)).not.toThrow();
    expect(amazonBookmarkletHref().startsWith('javascript:')).toBe(true);
    expect(amazonBookmarkletHref().length).toBeLessThan(60_000);
  });

  it('never loads remote code nor posts data', () => {
    expect(AMAZON_BOOKMARKLET_SOURCE).not.toMatch(/createElement\(['"]script/);
    expect(AMAZON_BOOKMARKLET_SOURCE).not.toMatch(/method:\s*['"]POST/i);
    expect(AMAZON_BOOKMARKLET_SOURCE).not.toMatch(/\beval\(|XMLHttpRequest|sendBeacon|https?:\/\//);
  });

  it('refuses to run outside amazon.it', async () => {
    const alert = vi.fn();
    await run({ location: { hostname: 'evil.example', pathname: '/' }, alert });
    expect(alert).toHaveBeenCalled();
    expect(document.getElementById('mt-amazon-export')).toBeNull();
  });

  it('reads the charges from the chosen date, the order products, and copies the export', async () => {
    const fetch = vi.fn(async (url: string) => ({
      ok: true,
      text: async () => orderPage(url.includes('1111111') ? 'Cavo USB-C 2m' : 'Altro'),
    }));
    const writeText = vi.fn(async (_text: string) => undefined);
    const location = {
      hostname: 'www.amazon.it',
      pathname: '/cpe/yourpayments/transactions',
      origin: 'https://www.amazon.it',
    };

    await run({
      location,
      fetch,
      prompt: () => '01/12/2026',
      alert: vi.fn(),
      confirm: vi.fn(),
      navigator: { clipboard: { writeText } },
    });

    const overlay = document.getElementById('mt-amazon-export')!;
    expect(overlay.textContent).toContain('1 addebiti e 1 ordini dal 2026-12-01');
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(fetch.mock.calls[0][0]).toBe(
      'https://www.amazon.it/gp/your-account/order-details?orderID=402-1111111-1111111',
    );

    const copy = [...overlay.querySelectorAll('button')].find((b) => b.textContent === 'Copia')!;
    copy.click();
    await vi.waitFor(() => expect(writeText).toHaveBeenCalled());

    const exported = parseAmazonExport(writeText.mock.calls[0][0])!;
    expect(exported.charges).toEqual([
      {
        orderNumber: '402-1111111-1111111',
        date: '2026-12-15',
        amount: 23.4,
        paymentMethod: 'Visa ****1234',
      },
      {
        orderNumber: '402-2222222-2222222',
        date: '2026-12-15',
        amount: -5,
        paymentMethod: 'Visa ****1234',
      },
    ]);
    expect(exported.orders).toEqual([
      {
        orderNumber: '402-1111111-1111111',
        items: [{ title: 'Cavo USB-C 2m', quantity: 1, price: 23.4 }],
      },
    ]);
    expect(sessionStorage.length).toBe(0);
  });
});
