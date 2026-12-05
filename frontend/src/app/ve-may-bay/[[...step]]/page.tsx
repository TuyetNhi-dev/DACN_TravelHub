import { notFound } from "next/navigation";
import { FlightBookingPage } from "@/components/flights/FlightBookingPage";
import { FlightPage } from "@/components/flights/FlightPage";
import { FlightSandboxPage } from "@/components/flights/FlightSandboxPage";
import { FLIGHT_BOOKING_STEP, parseFlightSearch } from "@/lib/flights/search";
import { firstParam, isResourceId } from "@/lib/route-params";
import "@/styles/flights.css";
import "@/styles/flight-prices.css";

export const metadata = {
  title: "Vé máy bay nội địa | SàiHành",
  description: "So sánh giá vé hợp đồng các chặng bay nội địa và gửi yêu cầu đặt vé cùng SàiHành.",
};

type Params = Promise<{ step?: string[] }>;
type SearchParams = Promise<Record<string, string | string[] | undefined>>;

/** Serves /ve-may-bay (search and results) and /ve-may-bay/dat-ve?offer=… (passenger details). */
export default async function FlightsPage({ params, searchParams }: { params: Params; searchParams: SearchParams }) {
  const [{ step = [] }, query] = await Promise.all([params, searchParams]);
  const values = Object.fromEntries(Object.entries(query).map(([key, value]) => [key, firstParam(value)]));
  const search = parseFlightSearch(values);
  return renderFlightRoute(step, values, search);
}

function renderFlightRoute(step: string[], values: Record<string, string | undefined>,
  search: ReturnType<typeof parseFlightSearch>) {
  const offerId = values.offer;
  if (step.length === 0) return <FlightPage key={JSON.stringify(search)} search={search} />;
  if (step.length === 1 && step[0] === "sandbox") return <FlightSandboxPage />;
  if (step.length === 1 && step[0] === FLIGHT_BOOKING_STEP && offerId && isResourceId(offerId)) {
    const returnOfferId = search.returnDate && isResourceId(values.returnOffer ?? "") ? values.returnOffer : undefined;
    return (
      <FlightBookingPage key={`${offerId}:${returnOfferId ?? ""}`} search={search} offerId={offerId}
        returnOfferId={returnOfferId} />
    );
  }
  notFound();
}
