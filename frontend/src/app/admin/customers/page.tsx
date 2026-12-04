import { AdminCustomersPage } from "@/components/admin/customers/AdminCustomersPage";

export const metadata = { title: "Quản trị khách hàng | SàiHành", robots: { index: false, follow: false } };

export default function AdminCustomers() {
  return <AdminCustomersPage />;
}
