"use client";

import Link from "next/link";
import { LoadingState } from "@/components/ui/StateMessage";
import { useAdminBriefing } from "@/hooks/useAdminBriefing";
import { PRIORITY_LABELS } from "@/lib/admin/assistant";
import type { AdminBriefing } from "@/types/admin-assistant";

function BriefingList({ briefing }: { briefing: AdminBriefing }) {
  return (
    <>
      <p className="adm-briefing-summary">{briefing.summary}</p>
      {!briefing.usedAi && <p className="adm-note">Tổng hợp theo quy tắc (không dùng AI).</p>}
      {briefing.tasks.length > 0 && (
        <ol className="adm-briefing-list">
          {briefing.tasks.map(task => (
            <li key={`${task.card.url}:${task.reason}`} className={`is-${task.priority}`}>
              <span className="adm-briefing-priority">{PRIORITY_LABELS[task.priority]}</span>
              <Link href={task.card.url}>{task.title}</Link>
              <p>{task.reason}</p>
            </li>
          ))}
        </ol>
      )}
    </>
  );
}

/** "Bản tin hôm nay": what needs doing across the whole scope of the session, most urgent first. */
export function BriefingPanel() {
  const { state, load } = useAdminBriefing();
  return (
    <section className="adm-panel adm-briefing" aria-labelledby="briefing-title">
      <div className="adm-panel-head">
        <h2 id="briefing-title">Bản tin hôm nay</h2>
        <button type="button" className="btn btn-outline btn-small" onClick={load}
          disabled={state.status === "loading"}>
          {state.status === "idle" ? "Xem bản tin" : "Làm mới"}
        </button>
      </div>
      {state.status === "idle" && (
        <p className="adm-note">Việc cần làm trong toàn bộ phạm vi của bạn, xếp theo mức ưu tiên. Chỉ đọc số liệu.</p>
      )}
      {state.status === "loading" && <LoadingState label="Đang tổng hợp việc cần làm…" />}
      {state.status === "error" && <p className="sh-error" role="alert">{state.message}</p>}
      {state.status === "ready" && <BriefingList briefing={state.briefing} />}
    </section>
  );
}
