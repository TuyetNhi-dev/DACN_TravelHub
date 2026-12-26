import { notFound } from "next/navigation";
import { DepartureForecastPage } from "@/components/admin/departures/DepartureForecastPage";
import { isResourceId } from "@/lib/route-params";

export const metadata = { title: "Dự báo số khách | SàiHành", robots: { index: false, follow: false } };

export default async function AdminDepartureForecast({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  if (!isResourceId(id)) notFound();
  return <DepartureForecastPage key={id} departureId={id} />;
}
