import { PriceSummary } from "@/components/bookings/PriceSummary";
import { formatCurrency, formatDate } from "@/lib/format";
import { tourEstimate } from "@/lib/tours/display";
import type { TourDeparture, TravelerCounts } from "@/types/tour";

/** Price lines shown before booking; mirrors BookingPricing.ForTour, and the server recalculates the total. */
export function TourEstimate({ departure, counts }: { departure: TourDeparture; counts: TravelerCounts }) {
  const { adultCount, childCount, infantCount } = counts;
  const lines = [
    {
      label: "Khởi hành – kết thúc",
      value: `${formatDate(departure.departureDate)} – ${formatDate(departure.returnDate)}`,
    },
    { label: `Người lớn × ${adultCount}`, value: formatCurrency(departure.adultPrice) },
  ];
  if (childCount > 0) {
    const childPrice = departure.childPrice ?? departure.adultPrice;
    lines.push({ label: `Trẻ em × ${childCount}`, value: formatCurrency(childPrice) });
  }
  if (infantCount > 0 && departure.infantPrice !== null) {
    lines.push({ label: `Em bé × ${infantCount}`, value: formatCurrency(departure.infantPrice) });
  }
  return <PriceSummary lines={lines} total={tourEstimate(departure, adultCount, childCount, infantCount)} />;
}
