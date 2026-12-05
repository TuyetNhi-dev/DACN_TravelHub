import type { TourRecommendations } from "@/types/recommendation";

/** Hotels and flights get the customer to the departure city, so they only matter to someone living elsewhere. */
export const TRAVEL_HELP_TITLE = "Dành cho khách ở tỉnh khác";

/** An empty group is hidden, and so is the whole section when every group is empty. */
export function hasAnyRecommendation(recommendations: TourRecommendations): boolean {
  return recommendations.tours.length > 0 || hasTravelHelp(recommendations);
}

export function hasTravelHelp(recommendations: TourRecommendations): boolean {
  return recommendations.hotels.length > 0 || recommendations.flights.length > 0;
}

/** The tour's departure city, read from whichever travel group has an entry. */
export function meetingCity(recommendations: TourRecommendations): string | null {
  return recommendations.hotels[0]?.item.city ?? recommendations.flights[0]?.item.destinationCity ?? null;
}

export function flightGroupTitle(city: string | null): string {
  return city ? `Vé máy bay tới ${city}` : "Vé máy bay tới nơi khởi hành";
}

export function hotelGroupTitle(city: string | null): string {
  return city ? `Nghỉ tại ${city} đêm trước ngày đi` : "Nghỉ đêm trước ngày đi";
}
