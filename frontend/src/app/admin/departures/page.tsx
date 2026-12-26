import { AdminDeparturesPage } from "@/components/admin/departures/AdminDeparturesPage";
import { firstParam, isResourceId } from "@/lib/route-params";

export const metadata = { title: "Lịch khởi hành | SàiHành", robots: { index: false, follow: false } };

type SearchParams = Promise<Record<string, string | string[] | undefined>>;

/** ?tourId= narrows the list to one tour (anything that is not an id is ignored); ?atRisk=1 (the dashboard card)
 * starts on "Nguy cơ thiếu khách". */
export default async function AdminDepartures({ searchParams }: { searchParams: SearchParams }) {
  const params = await searchParams;
  const tourId = firstParam(params.tourId);
  const atRisk = firstParam(params.atRisk) === "1";
  return <AdminDeparturesPage key={`${tourId}:${atRisk}`} initialTourId={isResourceId(tourId) ? tourId : ""}
    initialAtRisk={atRisk} />;
}
