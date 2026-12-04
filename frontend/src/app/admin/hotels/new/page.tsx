import { HotelCreatePage } from "@/components/admin/hotels/HotelCreatePage";

export const metadata = { title: "Thêm khách sạn | SàiHành", robots: { index: false, follow: false } };

export default function AdminHotelNew() {
  return <HotelCreatePage />;
}
