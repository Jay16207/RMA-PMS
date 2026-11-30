const inrFormatter = new Intl.NumberFormat('en-IN', {
  style: 'currency',
  currency: 'INR',
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

const MONTHS_SHORT = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'] as const;

/** Format monetary amount in Indian Rupees with Indian digit grouping (e.g. ₹12,34,567.00). */
export function formatINR(amount: number | string | null | undefined): string {
  if (amount === null || amount === undefined || amount === '') return '₹0.00';
  const num = typeof amount === 'string' ? Number(amount) : amount;
  if (Number.isNaN(num)) return '₹0.00';
  return inrFormatter.format(num);
}

/** Format ISO date string or Date into DD-MMM-YYYY (e.g. 26-Nov-2026). */
export function formatDateIN(input: string | Date | null | undefined): string {
  if (!input) return '—';
  const date = input instanceof Date ? input : new Date(input);
  if (Number.isNaN(date.getTime())) return '—';
  const day = String(date.getUTCDate()).padStart(2, '0');
  const mon = MONTHS_SHORT[date.getUTCMonth()];
  const year = date.getUTCFullYear();
  return `${day}-${mon}-${year}`;
}

/** Normalize financial year string into "FY YYYY-YY" format. */
export function formatFinancialYear(fy: string | null | undefined): string {
  if (!fy) return '—';
  const trimmed = fy.trim();
  return trimmed.toUpperCase().startsWith('FY') ? trimmed : `FY ${trimmed}`;
}

export const PAN_REGEX = /^[A-Z]{5}[0-9]{4}[A-Z]$/;
export const GSTIN_REGEX = /^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$/;
export const TAN_REGEX = /^[A-Z]{4}[0-9]{5}[A-Z]$/;
export const CIN_REGEX = /^[LU][0-9]{5}[A-Z]{2}[0-9]{4}[A-Z]{3}[0-9]{6}$/;
export const LLPIN_REGEX = /^[A-Z]{3}-[0-9]{4}$/;

export function isValidPan(pan: string): boolean {
  return PAN_REGEX.test(pan.trim().toUpperCase());
}

export function isValidGstin(gstin: string): boolean {
  return GSTIN_REGEX.test(gstin.trim().toUpperCase());
}

export function isValidTan(tan: string): boolean {
  return TAN_REGEX.test(tan.trim().toUpperCase());
}

export function isValidCinOrLlpin(val: string): boolean {
  const upper = val.trim().toUpperCase();
  return CIN_REGEX.test(upper) || LLPIN_REGEX.test(upper);
}
