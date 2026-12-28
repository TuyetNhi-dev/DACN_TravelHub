/** Mirrors TravelHub.Api.Features.Tours DTOs. Dates are Vietnamese calendar days "yyyy-mm-dd". */
/** GET /api/tours/destinations: destinations with at least one published tour. */
export interface TourDestination {
  id: string;
  name: string;
  tourCount: number;
}

/** One day of the /tours date filter (GET /api/tours/departure-days). */
export interface TourDayCount {
  date: string;
  tourCount: number;
}

/** One tour among the search box suggestions (GET /api/tours/suggest). */
export interface TourSuggestion {
  id: string;
  code: string;
  title: string;
  destination: string;
  basePrice: number;
}

export interface TourSuggestions {
  destinations: TourDestination[];
  tours: TourSuggestion[];
}

export interface TourSummary {
  id: string;
  code: string;
  title: string;
  destination: string;
  departureFrom: string | null;
  durationDays: number;
  durationNights: number;
  transport: string | null;
  basePrice: number;
  description: string | null;
  upcomingDepartureDates: string[];
}

/**
 * Mirrors UpcomingDepartureDto: one bookable departure leaving soon. Seats are counted when the API answers;
 * daysUntilDeparture is counted by the server from today in Vietnam.
 */
export interface UpcomingDeparture {
  departureId: string;
  tourId: string;
  tourCode: string;
  tourTitle: string;
  destination: string;
  departureFrom: string;
  departureDate: string;
  durationDays: number;
  durationNights: number;
  availableSeats: number;
  adultPrice: number;
  daysUntilDeparture: number;
}

export interface ItineraryDay {
  dayNumber: number;
  title: string;
  description: string | null;
}

export interface TourDeparture {
  id: string;
  departureFrom: string;
  departureDate: string;
  returnDate: string;
  capacity: number;
  availableSeats: number;
  adultPrice: number;
  childPrice: number | null;
  /** Null when the departure takes no infants. */
  infantPrice: number | null;
  /** Promotional departure: cancelling refunds nothing. */
  isNonRefundable: boolean;
  status: string;
  isBookable: boolean;
  /** Where this departure leaves from, for the route map; null without coordinates. */
  departurePoint: MapPoint | null;
  /** Guests needed for the trip to run (0 from an older API). */
  minGuests: number;
  /** Last day customers can book (sales close sales_close_days before departure); null when not on sale. */
  lastBookingDate?: string | null;
  /** Fare classes still before their last purchase day, dearest first; null when seats are not sold by class. */
  fares?: DepartureFare[] | null;
}

/** One fare class of a departure (revenue management); the server picks the same class when booking. */
export interface DepartureFare {
  code: string;
  name: string;
  adultPrice: number;
  /** Null: children pay this class's adult fare. */
  childPrice: number | null;
  /** Last day this class can be bought; null when it sells until the departure's cut-off. */
  lastPurchaseDate: string | null;
  /** Guests this class can still take in one order (0 = closed by its limit). */
  seatsAvailable: number;
}

/** A public place (city or landmark) on the tour map. */
export interface MapPoint {
  name: string;
  latitude: number;
  longitude: number;
}

/** Head count of one tour choice. Only adults and children take a seat. */
export interface TravelerCounts {
  adultCount: number;
  childCount: number;
  infantCount: number;
}

/** Mirrors TourImageDto; the first photo of a tour is its cover. */
export interface TourImage {
  url: string;
  alt: string | null;
}

/** Mirrors TourInclusionsDto: "Giá tour bao gồm" / "Không bao gồm", each in display order. */
export interface TourInclusions {
  included: string[];
  excluded: string[];
}

export interface TourDetail {
  tour: TourSummary;
  itinerary: ItineraryDay[];
  departures: TourDeparture[];
  images: TourImage[];
  inclusions: TourInclusions;
  /** Minutes a "Giữ chỗ" order holds its seats for payment (server setting). */
  holdMinutes: number;
  /** The destination on the map; null without coordinates (the map is then hidden). */
  destinationPoint: MapPoint | null;
}

/** Mirrors TourCollectionDto: a seasonal or themed group of tours. */
export interface TourCollection {
  slug: string;
  name: string;
  tagline: string | null;
  seasonLabel: string | null;
  /** Place whose photos represent the collection. */
  coverPlace: string | null;
  tourCount: number;
}

export interface TourCollectionDetail {
  collection: TourCollection;
  tours: TourSummary[];
}

/** Mirrors BudgetTourDto: the departure chosen for a tour and what the party would pay (no promotion). */
export interface BudgetTour {
  /** Its upcomingDepartureDates holds only the chosen date, so the card matches the total. */
  tour: TourSummary;
  departureId: string;
  departureDate: string;
  total: number;
  /** Budget − total: what is left, negative when over budget. */
  difference: number;
  reason: string;
}

/** Mirrors TourBudgetDto (GET /api/tours/budget). */
export interface TourBudget {
  budget: number;
  /** "2 người lớn + 1 trẻ em". */
  party: string;
  /** "Vừa ngân sách", at most 8. */
  fits: BudgetTour[];
  /** "Thêm chút nữa": at most 10% over, at most 3. */
  stretch: BudgetTour[];
}
