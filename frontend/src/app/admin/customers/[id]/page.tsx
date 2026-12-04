import { notFound } from "next/navigation";
import { CustomerProfilePage } from "@/components/admin/customers/CustomerProfilePage";
import { isResourceId } from "@/lib/route-params";

export const metadata = { title: "Hồ sơ khách hàng | SàiHành", robots: { index: false, follow: false } };

export default async function AdminCustomer({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  if (!isResourceId(id)) notFound();
  return <CustomerProfilePage key={id} customerId={id} />;
}
