/** Same as DepartureStatus.Sellable on the server: "Đảm bảo khởi hành" keeps selling, closed does not. */
const SELLABLE_STATUSES: readonly string[] = ["open", "guaranteed"];

export function isSellableStatus(status: string): boolean {
  return SELLABLE_STATUSES.includes(status);
}
