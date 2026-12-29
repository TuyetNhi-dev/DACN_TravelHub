import { notFound } from "next/navigation";
import { MyRequestPage } from "@/components/service-requests/MyRequestPage";
import { isResourceId } from "@/lib/route-params";

export const metadata = { title: "Chi tiết yêu cầu | SàiHành", robots: { index: false, follow: false } };

type Params = Promise<{ id: string }>;

export default async function RequestPage({ params }: { params: Params }) {
  const { id } = await params;
  if (!isResourceId(id)) notFound();
  return <MyRequestPage key={id} requestId={id} />;
}
