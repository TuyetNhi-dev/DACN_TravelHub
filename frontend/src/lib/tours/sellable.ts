/** Mirrors DepartureSales on the server: sales close this many days before departure (0–30). */
export const DEFAULT_SALES_CLOSE_DAYS = 2;
export const MAX_SALES_CLOSE_DAYS = 30;

/** Same as DepartureStatus.Sellable on the server: "Đảm bảo khởi hành" keeps selling, closed does not. */
const SELLABLE_STATUSES: readonly string[] = ["open", "guaranteed"];

export function isSellableStatus(status: string): boolean {
  return SELLABLE_STATUSES.includes(status);
}
