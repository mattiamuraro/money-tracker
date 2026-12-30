export interface Receivable {
  id: string;
  /** Causale. */
  description: string;
  /** Provenienza: who owes the money. */
  counterparty: string;
  amount: number;
  /** `YYYY-MM-DD` */
  startDate: string;
  /** `YYYY-MM-DD`, null when unknown. */
  expectedCloseDate: string | null;
  /** `YYYY-MM-DD` when collected, null while open. */
  closedDate: string | null;
  modifiedAt?: string;
}

export interface ReceivableFormModel {
  description: string;
  counterparty: string;
  amount: number | null;
  startDate: string;
  expectedCloseDate: string;
}
