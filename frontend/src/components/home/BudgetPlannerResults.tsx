import { LISTING_CARD_SIZES, TourCard } from "@/components/home/TourCard";
import { CardSkeletons } from "@/components/ui/Skeleton";
import { EmptyState, ErrorState } from "@/components/ui/StateMessage";
import type { BudgetState } from "@/hooks/useBudgetTours";
import { formatCurrency, vietnamToday } from "@/lib/format";
import { departureLabel, differenceLabel, emptyHints } from "@/lib/tours/budget";
import { tourDuration } from "@/lib/tours/display";
import type { BudgetTour } from "@/types/tour";

/** Loading, error, empty, or the two groups. Every figure is the server's (catalogue prices, booking formula). */
export function BudgetPlannerResults({ state, onRetry }: { state: BudgetState; onRetry: () => void }) {
  if (state.status === "idle") return null;
  if (state.status === "loading") return <CardSkeletons count={3} label="Đang tìm tour vừa ngân sách" />;
  if (state.status === "error") return <ErrorState error={state.error} onRetry={onRetry} />;
  const { result, form } = state;
  if (result.fits.length + result.stretch.length === 0) {
    return (
      <EmptyState title={`Chưa có tour nào cho ${result.party} với ${formatCurrency(result.budget)}`}>
        <ul className="budget-empty-hints">
          {emptyHints(form).map(hint => <li key={hint}>{hint}</li>)}
        </ul>
      </EmptyState>
    );
  }
  return (
    <div className="budget-results" aria-live="polite">
      <BudgetGroup title="Vừa ngân sách" items={result.fits} />
      <BudgetGroup title="Thêm chút nữa" note="Vượt ngân sách tối đa 10%." items={result.stretch} />
      <p className="budget-fine">
        Giá theo lịch khởi hành trên hệ thống, tính như khi đặt tour và chưa trừ mã giảm giá. Số chỗ được kiểm tra lại
        khi đặt.
      </p>
    </div>
  );
}

function BudgetGroup({ title, note, items }: { title: string; note?: string; items: BudgetTour[] }) {
  if (items.length === 0) return null;
  return (
    <section className="budget-group" aria-label={title}>
      <h3>{title} <span>({items.length})</span></h3>
      {note && <p className="budget-group-note">{note}</p>}
      <ul className="budget-grid">
        {items.map(item => (
          <li key={item.departureId}>
            <TourCard tour={item.tour} sizes={LISTING_CARD_SIZES} />
            <BudgetLine item={item} />
          </li>
        ))}
      </ul>
    </section>
  );
}

function BudgetLine({ item }: { item: BudgetTour }) {
  return (
    <div className="budget-line">
      <p className="budget-line-total">
        <span>Tổng dự kiến</span> <strong>{formatCurrency(item.total)}</strong>
        <span className={item.difference >= 0 ? "budget-diff is-left" : "budget-diff is-over"}>
          {differenceLabel(item)}
        </span>
      </p>
      <p className="budget-line-meta">
        Khởi hành {departureLabel(item.departureDate, vietnamToday())} · {tourDuration(item.tour)}
      </p>
    </div>
  );
}
