import { notFound } from "next/navigation";
import { HotelEditPage } from "@/components/admin/hotels/HotelEditPage";
import { isResourceId } from "@/lib/route-params";

export const metadata = { title: "Sửa khách sạn | SàiHành", robots: { index: false, follow: false } };

export default async function AdminHotelEdit({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  if (!isResourceId(id)) notFound();
  return <HotelEditPage key={id} hotelId={id} />;
}
