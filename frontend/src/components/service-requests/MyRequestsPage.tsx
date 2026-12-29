"use client";

import Link from "next/link";
import { RequestStatusBadge, ServiceTypeLabel } from "@/components/admin/ServiceRequestsAdminPage";
import { Badge } from "@/components/ui/Badge";
import { Breadcrumb } from "@/components/ui/Breadcrumb";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useRequireSession } from "@/hooks/useRequireSession";
import { useResource } from "@/hooks/useResource";
import { formatDateTime } from "@/lib/format";
import { getMyServiceRequests } from "@/services/my-service-requests";
import type { MyServiceRequestSummary } from "@/types/service-request";

export const MY_REQUESTS_HREF = "/yeu-cau-cua-toi";

export function MyRequestsPage() {
  const { session } = useRequireSession();
  const { state, retry } = useResource(session ? `my-requests:${session.user.id}` : null, getMyServiceRequests);
  return (
    <main id="main-content" className="container sh-page">
      <div className="sh-page-head">
        <Breadcrumb items={[{ label: "Tài khoản", href: "/tai-khoan" }, { label: "Yêu cầu của tôi" }]} />
        <h1>Yêu cầu của tôi</h1>
        <p>Các yêu cầu tư vấn bạn gửi khi đã đăng nhập, cùng câu trả lời của SàiHành.</p>
      </div>
      {state.status === "loading" && <LoadingState label="Đang tải yêu cầu…" />}
      {state.status === "error" && <ErrorState error={state.error} onRetry={retry} />}
      {state.status === "ready" && state.data.length === 0 && (
        <EmptyState title="Bạn chưa gửi yêu cầu nào">
          <p>Cần vé tham quan, thuê xe, visa hay tour đoàn? Gửi yêu cầu để được tư vấn.</p>
          <div className="sh-state-actions">
            <Link className="btn btn-primary" href="/dich-vu">Xem dịch vụ</Link>
          </div>
        </EmptyState>
      )}
      {state.status === "ready" && state.data.length > 0 && (
        <ul className="sh-booking-list">
          {state.data.map(request => <RequestItem key={request.id} request={request} />)}
        </ul>
      )}
    </main>
  );
}

function RequestItem({ request }: { request: MyServiceRequestSummary }) {
  const href = `${MY_REQUESTS_HREF}/${encodeURIComponent(request.id)}`;
  return (
    <li className="sh-panel sh-booking-card">
      <div>
        <div className="sh-booking-meta">
          <RequestStatusBadge status={request.status} />
          {request.unreadMessages > 0 && <Badge tone="warning">Có trả lời mới</Badge>}
          <span>Mã {request.code}</span>
        </div>
        <h2><Link href={href}><ServiceTypeLabel type={request.serviceType} /></Link></h2>
        <p>
          Gửi lúc {formatDateTime(request.createdAt)}
          {request.lastMessageAt && ` · Tin gần nhất ${formatDateTime(request.lastMessageAt)}`}
        </p>
      </div>
      <div className="sh-booking-price">
        <Link className="btn btn-outline" href={href}>Xem chi tiết</Link>
      </div>
    </li>
  );
}
