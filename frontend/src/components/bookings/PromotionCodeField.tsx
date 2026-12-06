"use client";

import { formatCurrency } from "@/lib/format";
import type { PromotionCodeState } from "@/hooks/usePromotionCode";

/**
 * Lets the customer try a mã giảm giá before booking. The discount shown is a preview; the server checks the code
 * again when the order is created and is the only place a use is taken.
 */
export function PromotionCodeField({ promo, idPrefix }: { promo: PromotionCodeState; idPrefix: string }) {
  const statusId = `${idPrefix}-promo-status`;
  const status = promo.message
    ?? (promo.stale ? "Số khách hoặc ngày đã đổi, vui lòng bấm Áp dụng lại." : null);
  return (
    <div>
      <label className="sh-field">Mã giảm giá
        <input name="promotionCode" value={promo.input} maxLength={60} autoComplete="off" aria-describedby={statusId}
          onChange={event => promo.setInput(event.target.value)}
          onKeyDown={event => { if (event.key === "Enter") { event.preventDefault(); void promo.apply(); } }} />
      </label>
      <div className="sh-state-actions">
        <button type="button" className="btn btn-outline" disabled={promo.busy || !promo.input.trim()}
          onClick={() => void promo.apply()}>{promo.busy ? "Đang kiểm tra…" : "Áp dụng"}</button>
        {promo.code && <button type="button" className="btn btn-ghost" onClick={promo.clear}>Bỏ mã</button>}
      </div>
      <div id={statusId} role="status">
        {status && <p className="sh-error">{status}</p>}
        {promo.code && (
          <p className="sh-success">Mã {promo.code}: giảm {formatCurrency(promo.discount)} (tạm tính)</p>
        )}
      </div>
    </div>
  );
}
