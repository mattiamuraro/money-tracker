/**
 * Source of the "Export Amazon" bookmarklet, kept readable here so it can be reviewed before it is
 * installed. It runs only when clicked, only on amazon.it, and only reads:
 * - it never loads code from elsewhere and never sends data anywhere but the user's clipboard or a
 *   downloaded file;
 * - its only requests are GETs to amazon.it order pages (same origin, the user's own session);
 * - to see older charges it clicks the "next page" button of the Transactions page, as the user would.
 *
 * Flow: on the Transactions page it asks the first date to export, reads the charges (date, amount,
 * payment method, order number) page after page, opens each order to read its products, and copies
 * the result as JSON, to be pasted in the Amazon reconciliation wizard. If a page change reloads the
 * page, clicking the bookmarklet again continues where it stopped (progress is kept in sessionStorage).
 *
 * Constraint: the source is a String.raw template, so it must contain no backtick and no dollar-brace.
 */
export const AMAZON_BOOKMARKLET_SOURCE = String.raw`(async () => {
  'use strict';
  const VERSION = 1;
  const STORE = 'money-tracker.amazon-export';
  const TX_PATH = '/cpe/yourpayments/transactions';
  const MAX_PAGES = 40;
  const ORDER_DELAY_MS = 800;
  const PREFIX = 'Money Tracker: ';

  if (!/(^|\.)amazon\.it$/.test(location.hostname)) {
    alert(PREFIX + 'apri amazon.it, vai su "I tuoi pagamenti > Transazioni" e clicca di nuovo il preferito.');
    return;
  }
  if (!location.pathname.startsWith(TX_PATH)) {
    if (confirm(PREFIX + 'apro la pagina Transazioni di Amazon? Quando è caricata clicca di nuovo il preferito.')) {
      location.href = location.origin + TX_PATH;
    }
    return;
  }
  if (document.getElementById('mt-amazon-export')) return;

  const MONTHS = {
    gen: 1, gennaio: 1, feb: 2, febbraio: 2, mar: 3, marzo: 3, apr: 4, aprile: 4, mag: 5, maggio: 5,
    giu: 6, giugno: 6, lug: 7, luglio: 7, ago: 8, agosto: 8, set: 9, sett: 9, settembre: 9,
    ott: 10, ottobre: 10, nov: 11, novembre: 11, dic: 12, dicembre: 12,
    jan: 1, january: 1, february: 2, march: 3, april: 4, may: 5, jun: 6, june: 6, jul: 7, july: 7,
    aug: 8, august: 8, sep: 9, september: 9, oct: 10, october: 10, dec: 12, december: 12
  };
  const ORDER_RE = /\b(\d{3}-\d{7}-\d{7}|D\d{2}-\d{7}-\d{7})\b/;
  const ORDER_RE_ALL = new RegExp(ORDER_RE.source, 'g');
  const DATE_RE = /(\d{1,2})\s+([a-zA-Zà-ú]{3,10})\.?\s+(\d{4})/;
  const AMOUNT_RE = /([-+−–]?)\s*(?:€|EUR)?\s*(\d{1,3}(?:\.\d{3})+,\d{2}|\d+,\d{2})/;
  const CARD_RE = /([A-Za-z][A-Za-z .]{1,30}?)\s*(?:\*{2,}|•{2,}|termina(?:nte)?\s+(?:con|in|per))\s*(\d{4})/i;

  const pad = (n) => String(n).padStart(2, '0');
  const iso = (y, m, d) => y + '-' + pad(m) + '-' + pad(d);
  const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
  const clean = (text) => (text || '').replace(/\s+/g, ' ').trim();

  const parseDate = (text) => {
    const m = DATE_RE.exec(text || '');
    if (!m) return null;
    const month = MONTHS[m[2].toLowerCase()];
    return month ? iso(Number(m[3]), month, Number(m[1])) : null;
  };
  /* Charges are shown as "-23,40 EUR", refunds as "+5,00 EUR": charges positive, refunds negative. */
  const parseAmount = (text) => {
    const m = AMOUNT_RE.exec(text || '');
    if (!m) return null;
    const value = Number(m[2].replace(/\./g, '').replace(',', '.'));
    return m[1] === '+' ? -value : value;
  };
  const parseUserDate = (text) => {
    const m = /^\s*(\d{1,2})[\/.-](\d{1,2})[\/.-](\d{4})\s*$/.exec(text || '');
    return m ? iso(Number(m[3]), Number(m[2]), Number(m[1])) : null;
  };

  /* ── Progress overlay (text only, no HTML from the page) ── */
  const overlay = document.createElement('div');
  overlay.id = 'mt-amazon-export';
  overlay.setAttribute('role', 'dialog');
  overlay.style.cssText = 'position:fixed;z-index:2147483647;right:16px;bottom:16px;width:360px;max-width:calc(100vw - 32px);' +
    'background:#0f172a;color:#e2e8f0;border:1px solid #8b5cf6;border-radius:14px;padding:16px;' +
    'font:14px/1.45 system-ui,sans-serif;box-shadow:0 12px 40px rgba(0,0,0,.4)';
  const title = document.createElement('strong');
  title.textContent = 'Money Tracker - export Amazon';
  const status = document.createElement('p');
  status.style.margin = '8px 0';
  const actions = document.createElement('div');
  actions.style.cssText = 'display:flex;gap:8px;flex-wrap:wrap';
  overlay.append(title, status, actions);
  document.body.append(overlay);
  const say = (text) => { status.textContent = text; };
  const button = (label, onClick, primary) => {
    const b = document.createElement('button');
    b.type = 'button';
    b.textContent = label;
    b.style.cssText = 'cursor:pointer;border-radius:8px;padding:6px 12px;border:1px solid #8b5cf6;' +
      (primary ? 'background:#8b5cf6;color:#fff' : 'background:transparent;color:#e2e8f0');
    b.addEventListener('click', onClick);
    actions.append(b);
    return b;
  };
  const close = () => overlay.remove();

  /* ── Saved progress: lets the export continue after a page reload ── */
  const load = () => {
    try { return JSON.parse(sessionStorage.getItem(STORE) || 'null'); } catch (e) { return null; }
  };
  const save = (state) => sessionStorage.setItem(STORE, JSON.stringify(state));

  let state = load();
  if (!state || Date.now() - state.startedAt > 30 * 60 * 1000) {
    const now = new Date();
    const first = new Date(now.getFullYear(), now.getMonth() - 1, 1);
    const suggested = pad(first.getDate()) + '/' + pad(first.getMonth() + 1) + '/' + first.getFullYear();
    const answer = prompt(PREFIX + 'da quale data esporto gli addebiti? (gg/mm/aaaa)', suggested);
    if (answer === null) { close(); return; }
    const from = parseUserDate(answer);
    if (!from) { alert(PREFIX + 'data non valida: usa il formato gg/mm/aaaa.'); close(); return; }
    state = { startedAt: Date.now(), from: from, pages: 0, charges: {} };
    save(state);
  }

  /* ── Reading the charges of the current page ── */
  const findDate = (box) => {
    const own = parseDate(box.innerText);
    if (own) return own;
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_ELEMENT);
    walker.currentNode = box;
    let node;
    while ((node = walker.previousNode())) {
      if (node.children.length > 0) continue;
      const text = clean(node.textContent);
      if (text.length > 0 && text.length <= 40) {
        const date = parseDate(text);
        if (date) return date;
      }
    }
    return null;
  };

  const readPage = () => {
    const links = Array.from(document.querySelectorAll('a[href*="orderID="], a[href*="orderId="], a[href*="order-details"]'));
    const anchors = links.length > 0 ? links : Array.from(document.querySelectorAll('body *'))
      .filter((el) => el.children.length === 0 && ORDER_RE.test(el.textContent || ''));
    const boxes = new Set();
    const found = [];
    const seen = {};
    for (const anchor of anchors) {
      const order = (ORDER_RE.exec(anchor.textContent || '') || ORDER_RE.exec(decodeURIComponent(anchor.getAttribute('href') || '')) || [])[1];
      if (!order) continue;
      let box = anchor;
      while (box.parentElement && box !== document.body && !AMOUNT_RE.test(box.innerText || '')) box = box.parentElement;
      if (boxes.has(box) || box === document.body) continue;
      const text = box.innerText || '';
      if (new Set(text.match(ORDER_RE_ALL) || []).size > 1) continue;
      boxes.add(box);
      const amount = parseAmount(text);
      const date = findDate(box);
      if (amount === null || amount === 0 || !date) continue;
      const card = CARD_RE.exec(text);
      const base = order + '|' + date + '|' + amount;
      seen[base] = (seen[base] || 0) + 1;
      found.push({
        key: base + '|' + seen[base],
        orderNumber: order,
        date: date,
        amount: amount,
        paymentMethod: card ? clean(card[1]) + ' ****' + card[2] : null
      });
    }
    return found;
  };

  const findNext = () => Array.from(document.querySelectorAll('input[type="submit"], button, a'))
    .find((el) => {
      const label = [el.value, el.textContent, el.getAttribute('aria-label'), el.getAttribute('name')].join(' ');
      return /successiv|next/i.test(label) && !el.disabled &&
        !el.closest('[aria-disabled="true"], .a-button-disabled, .a-disabled');
    });

  const signature = () => readPage().map((c) => c.key).join(',');

  try {
    for (;;) {
      const charges = readPage();
      state.pages += 1;
      for (const c of charges) state.charges[c.key] = c;
      save(state);
      const oldest = charges.reduce((min, c) => (c.date < min ? c.date : min), '9999-12-31');
      say('Pagina ' + state.pages + ': ' + Object.keys(state.charges).length + ' addebiti letti...');
      const next = findNext();
      if (charges.length === 0 || oldest < state.from || !next || state.pages >= MAX_PAGES) break;
      const before = signature();
      next.click();
      let changed = false;
      for (let i = 0; i < 40 && !changed; i++) {
        await sleep(300);
        changed = signature() !== before;
      }
      if (!changed) break;
    }

    const charges = Object.values(state.charges)
      .filter((c) => c.date >= state.from)
      .map((c) => ({ orderNumber: c.orderNumber, date: c.date, amount: c.amount, paymentMethod: c.paymentMethod }));
    if (charges.length === 0) {
      sessionStorage.removeItem(STORE);
      say('Nessun addebito trovato dal ' + state.from + '. Se nella pagina ce ne sono, la sua struttura è cambiata: segnalalo.');
      button('Chiudi', close, true);
      return;
    }

    /* ── Products of each order (GET of the order page, same origin) ── */
    const readItems = (doc) => {
      const pick = (selector) => Array.from(doc.querySelectorAll(selector));
      let nodes = pick('[data-component="itemTitle"], .yohtmlc-product-title, .a-fixed-left-grid-col .a-row > a.a-link-normal');
      if (nodes.length === 0) nodes = pick('a[href*="/dp/"], a[href*="/gp/product/"]');
      const items = new Map();
      for (const node of nodes) {
        const text = clean(node.textContent);
        if (text.length < 3 || text.length > 300 || /acquista di nuovo|buy it again|visualizza|recensione|restitu|problema|traccia/i.test(text)) continue;
        if (items.has(text)) continue;
        const box = node.closest('[data-component="purchasedItems"] .a-fixed-left-grid, .a-fixed-left-grid, .yohtmlc-item, li, tr');
        const priceNode = box && box.querySelector('[data-component="unitPrice"] .a-offscreen, .a-price .a-offscreen, .a-color-price');
        const price = priceNode ? parseAmount(priceNode.textContent) : null;
        items.set(text, price && price > 0 ? price : null);
      }
      return Array.from(items, (entry) => ({ title: entry[0], quantity: 1, price: entry[1] })).slice(0, 50);
    };
    const fetchItems = async (order) => {
      const urls = ['/gp/your-account/order-details?orderID=' + encodeURIComponent(order)];
      if (order.startsWith('D')) urls.push('/gp/digital/your-account/order-summary.html?orderID=' + encodeURIComponent(order));
      for (const url of urls) {
        const response = await fetch(location.origin + url, { credentials: 'same-origin' });
        if (!response.ok) continue;
        const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
        const items = readItems(doc);
        if (items.length > 0) return items;
      }
      return [];
    };

    /* Refunds are exported too (Money Tracker skips them), but their products are not needed. */
    const paid = charges.filter((c) => c.amount > 0);
    const orderNumbers = Array.from(new Set(paid.map((c) => c.orderNumber)));
    const orders = [];
    for (let i = 0; i < orderNumbers.length; i++) {
      say('Leggo i prodotti: ordine ' + (i + 1) + ' di ' + orderNumbers.length + '...');
      let items = [];
      try { items = await fetchItems(orderNumbers[i]); } catch (e) { items = []; }
      orders.push({ orderNumber: orderNumbers[i], items: items });
      if (i < orderNumbers.length - 1) await sleep(ORDER_DELAY_MS);
    }
    sessionStorage.removeItem(STORE);

    const json = JSON.stringify({
      version: VERSION,
      source: location.hostname,
      generatedAt: new Date().toISOString(),
      from: state.from,
      orders: orders,
      charges: charges
    });
    const withoutItems = orders.filter((o) => o.items.length === 0).length;
    const summary = paid.length + ' addebiti e ' + orders.length + ' ordini dal ' + state.from +
      (withoutItems ? ' (' + withoutItems + ' ordini senza prodotti letti)' : '') + '.';

    const copy = async () => {
      try {
        await navigator.clipboard.writeText(json);
      } catch (e) {
        const area = document.createElement('textarea');
        area.value = json;
        overlay.append(area);
        area.select();
        document.execCommand('copy');
        area.remove();
      }
      say(summary + ' Copiato: incollalo nel wizard Amazon di Money Tracker.');
    };
    say(summary + ' Copialo e incollalo nel wizard Amazon di Money Tracker.');
    button('Copia', copy, true);
    button('Scarica file', () => {
      const link = document.createElement('a');
      link.href = URL.createObjectURL(new Blob([json], { type: 'application/json' }));
      link.download = 'amazon-export-' + state.from + '.json';
      link.click();
      setTimeout(() => URL.revokeObjectURL(link.href), 1000);
    });
    button('Chiudi', close);
  } catch (error) {
    say('Errore: ' + (error && error.message ? error.message : error) + '. Clicca di nuovo il preferito per riprovare.');
    button('Chiudi', close, true);
  }
})();`;

/** `javascript:` URL to drag to the bookmarks bar. */
export const amazonBookmarkletHref = (): string =>
  'javascript:' + encodeURIComponent(AMAZON_BOOKMARKLET_SOURCE);

/** Amazon page where the bookmarklet is meant to be used. */
export const AMAZON_TRANSACTIONS_URL = 'https://www.amazon.it/cpe/yourpayments/transactions';
