/** JSON produced by the Amazon export bookmarklet. */
export interface AmazonExport {
  version: number;
  from?: string;
  orders: {
    orderNumber: string;
    items: { title: string; quantity?: number; price?: number | null }[];
  }[];
  charges: { orderNumber: string; date: string; amount: number; paymentMethod?: string | null }[];
}

export interface AmazonImportResult {
  imported: number;
  alreadyPresent: number;
  refundsSkipped: number;
  pending: number;
}

export interface AmazonOrderItem {
  title: string;
  quantity: number;
  price: number | null;
}

export interface AmazonCharge {
  id: string;
  orderNumber: string;
  /** `YYYY-MM-DD` */
  chargeDate: string;
  amount: number;
  paymentMethod: string | null;
  items: AmazonOrderItem[];
  suggestedCategoryId: string | null;
}

/** Card payment with "Amazon" in the description, not yet explained by a charge. */
export interface AmazonCardPayment {
  id: string;
  description: string;
  /** `YYYY-MM-DD` */
  date: string;
  amount: number;
  paymentCategoryId: string;
  category: string;
}

export interface AmazonMatch {
  chargeId: string;
  paymentId: string;
  isUncertain: boolean;
}

export interface AmazonReconciliation {
  charges: AmazonCharge[];
  payments: AmazonCardPayment[];
  matches: AmazonMatch[];
}

export interface AmazonAssignment {
  paymentId: string;
  chargeId: string | null;
  categoryId: string | null;
}

export interface AmazonReconciliationRequest {
  assignments: AmazonAssignment[];
  ignoredChargeIds: string[];
  updateDescriptions: boolean;
}

/** Opaque data returned by a reconciliation, sent back as is to undo it. */
export interface AmazonReconciliationUndo {
  payments: { paymentId: string; paymentCategoryId: string; description: string }[];
  linkedChargeIds: string[];
  ignoredChargeIds: string[];
}

export interface AmazonReconciliationResult {
  linked: number;
  categoriesChanged: number;
  ignored: number;
  undo: AmazonReconciliationUndo;
}

/** How a payment got its charge in the wizard. */
export type AmazonPairKind = 'auto' | 'uncertain' | 'manual';

export interface AmazonPair {
  chargeId: string;
  kind: AmazonPairKind;
}

/** Row of the pairing step: a card payment and the charge paired with it, if any. */
export interface AmazonPairingRow {
  payment: AmazonCardPayment;
  charge: AmazonCharge | null;
  kind: AmazonPairKind | null;
  /** Paired by hand with a charge of a different amount. */
  amountDiffers: boolean;
}

export type AmazonWizardStep = 1 | 2 | 3;

/**
 * Parses what the user pasted or uploaded. Returns null when it is not a bookmarklet export, so
 * the page can explain what to paste instead of sending garbage to the API.
 */
export function parseAmazonExport(text: string): AmazonExport | null {
  let data: unknown;
  try {
    data = JSON.parse(text.trim());
  } catch {
    return null;
  }
  if (!data || typeof data !== 'object') return null;
  const candidate = data as Partial<AmazonExport>;
  if (!Array.isArray(candidate.charges) || !Array.isArray(candidate.orders ?? [])) return null;
  const chargesValid = candidate.charges.every(
    (c) =>
      !!c &&
      typeof c.orderNumber === 'string' &&
      typeof c.date === 'string' &&
      /^\d{4}-\d{2}-\d{2}$/.test(c.date) &&
      typeof c.amount === 'number' &&
      Number.isFinite(c.amount),
  );
  if (!chargesValid) return null;
  return {
    version: typeof candidate.version === 'number' ? candidate.version : 1,
    from: candidate.from,
    orders: (candidate.orders ?? []).filter(
      (o) => !!o && typeof o.orderNumber === 'string' && Array.isArray(o.items),
    ),
    charges: candidate.charges,
  };
}
