import { MyRequestsPage } from "@/components/service-requests/MyRequestsPage";

export const metadata = { title: "Yêu cầu của tôi | SàiHành", robots: { index: false, follow: false } };

export default function RequestsPage() {
  return <MyRequestsPage />;
}
