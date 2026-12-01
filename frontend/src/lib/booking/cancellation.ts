import { formatCurrency } from "@/lib/format";
import type { CancellationQuote, CancellationTier } from "@/types/booking";

/**
 * Rows of the fee table, furthest departure first: "Từ 15 ngày trở lên", "8–14 ngày", …, "Trong ngày khởi hành".
 * Built from the server's tiers so the page always shows what is charged.
 */
export function cancellationTierRows(tiers: CancellationTier[]): { when: string; fee: string }[] {
  const sorted = [...tiers].sort((a, b) => b.minDaysBefore - a.minDaysBefore);
  return sorted.map((tier, index) => {
    const upper = index === 0 ? null : sorted[index - 1].minDaysBefore - 1;
    const when = tier.minDaysBefore === 0 && upper === 0 ? "Trong ngày khởi hành"
      : upper === null ? `Từ ${tier.minDaysBefore} ngày trở lên trước ngày đi`
        : upper === tier.minDaysBefore ? `${upper} ngày trước ngày đi`
          : `${tier.minDaysBefore}–${upper} ngày trước ngày đi`;
    return { when, fee: tier.feePercent >= 100 ? "100% (không hoàn tiền)" : `${tier.feePercent}% giá trị đơn` };
  });
}

/** What the cancel dialog tells the customer before a paid tour is cancelled. */
export function cancellationQuoteText(quote: CancellationQuote): string {
  if (quote.nonRefundable) return "Đơn đặt theo giá ưu đãi: hủy đơn không được hoàn tiền.";
  if (quote.refundAmount <= 0) return `Hủy trước ${quote.daysBeforeDeparture} ngày: phí 100%, không được hoàn tiền.`;
  return `Hủy trước ${quote.daysBeforeDeparture} ngày khởi hành: phí ${quote.feePercent}% `
    + `(${formatCurrency(quote.fee)}). Số tiền hoàn lại: ${formatCurrency(quote.refundAmount)}.`;
}
