"use client";

import { useSectionSave } from "@/hooks/useSectionSave";
import { recomputeForecasts } from "@/services/admin-forecasts";
import { useAdmin } from "../shell/AdminProvider";
import { SectionMessage } from "../tours/SectionMessage";

/** "Tính lại" (admins only, audited): runs the nightly forecast now, then reloads the list. */
export function ForecastRecomputeButton({ onDone }: { onDone: () => void }) {
  const { context } = useAdmin();
  const { busy, message, save } = useSectionSave();
  if (!context.capabilities.manageStaff) return null;
  async function run() {
    const ok = await save(recomputeForecasts, result => `Đã tính lại dự báo cho ${result.computed} lịch.`);
    if (ok) onDone();
  }
  return (
    <div className="adm-actions">
      <button type="button" className="btn btn-outline btn-small" disabled={busy} onClick={() => void run()}>
        {busy ? "Đang tính…" : "Tính lại dự báo"}
      </button>
      <SectionMessage message={message} />
    </div>
  );
}
