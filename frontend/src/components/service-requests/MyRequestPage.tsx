"use client";

import { useEffect, useState } from "react";
import { RequestStatusBadge, ServiceTypeLabel } from "@/components/admin/ServiceRequestsAdminPage";
import { Breadcrumb } from "@/components/ui/Breadcrumb";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useNewRequestCount } from "@/hooks/useNewRequestCount";
import { useRequireSession } from "@/hooks/useRequireSession";
import { useResource } from "@/hooks/useResource";
import { ApiError } from "@/lib/api-client";
import { describeDetails } from "@/lib/admin/service-requests";
import { formatDateTime } from "@/lib/format";
import { getMyServiceRequest, replyToMyServiceRequest } from "@/services/my-service-requests";
import type { MyServiceRequestDetail } from "@/types/service-request";
import { MessageComposer } from "./MessageComposer";
import { MessageThread } from "./MessageThread";
import { MY_REQUESTS_HREF } from "./MyRequestsPage";

export function MyRequestPage({ requestId }: { requestId: string }) {
  const { session } = useRequireSession();
  const { state, retry, replace } = useResource(session ? `my-request:${requestId}` : null,
    signal => getMyServiceRequest(requestId, signal));
  const { refreshMine } = useNewRequestCount();
  const ready = state.status === "ready";
  // Opening the request read its replies on the server, so the red dot is loaded again.
  useEffect(() => { if (ready) refreshMine(); }, [ready, refreshMine]);
  return (
    <main id="main-content" className="container sh-page">
      <div className="sh-page-head">
        <Breadcrumb items={[{ label: "Yêu cầu của tôi", href: MY_REQUESTS_HREF }, { label: "Chi tiết yêu cầu" }]} />
        <h1>Chi tiết yêu cầu</h1>
      </div>
      {state.status === "loading" && <LoadingState label="Đang tải yêu cầu…" />}
      {state.status === "error" && (
        <ErrorState error={state.error} onRetry={retry} backHref={MY_REQUESTS_HREF} backLabel="Yêu cầu của tôi" />
      )}
      {state.status === "ready" && <RequestBody detail={state.data} onChanged={replace} />}
    </main>
  );
}

function RequestBody({ detail, onChanged }:
  { detail: MyServiceRequestDetail; onChanged: (detail: MyServiceRequestDetail) => void }) {
  const { summary } = detail;
  const lines = describeDetails(summary.serviceType, detail.details);
  return (
    <div className="sr-mine">
      <section className="admin-card" aria-labelledby="mine-head">
        <div className="admin-request-head">
          <div>
            <h2 id="mine-head">{summary.code}</h2>
            <ServiceTypeLabel type={summary.serviceType} />
          </div>
          <RequestStatusBadge status={summary.status} />
        </div>
        <dl className="admin-dl">
          <dt>Ngày gửi</dt><dd>{formatDateTime(summary.createdAt)}</dd>
          {lines.map(line => (
            <div key={line.label} className="admin-dl-row"><dt>{line.label}</dt><dd>{line.value}</dd></div>
          ))}
        </dl>
        {detail.customerNote && <p className="admin-quote">{detail.customerNote}</p>}
      </section>
      <Conversation detail={detail} onChanged={onChanged} />
    </div>
  );
}

function Conversation({ detail, onChanged }:
  { detail: MyServiceRequestDetail; onChanged: (detail: MyServiceRequestDetail) => void }) {
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function send(message: string) {
    setBusy(true);
    setError(null);
    try {
      onChanged(await replyToMyServiceRequest(detail.summary.id, message));
      setText("");
      return true;
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Chưa gửi được tin nhắn. Vui lòng thử lại.");
      return false;
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="admin-card" aria-labelledby="mine-thread">
      <h2 id="mine-thread">Trao đổi với SàiHành</h2>
      <MessageThread messages={detail.messages} viewer="customer" />
      {error && <p className="sh-error" role="alert">{error}</p>}
      <MessageComposer label="Trả lời" submitLabel="Gửi tin nhắn" value={text} onChange={setText}
        onSubmit={send} busy={busy} hint="Nhân viên phụ trách sẽ thấy tin của bạn trong hệ thống" />
    </section>
  );
}
