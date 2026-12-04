/** Hotel editor of the back office (AdminHotelDtos on the server). Prices are partner contract quotes. */
export type HotelStatus = "active" | "inactive";
/** "expired" is never set by a screen but may sit on old rows. */
export type HotelOfferStatus = "active" | "disabled" | "expired";

export interface AdminHotelSummary {
  id: string;
  name: string;
  locationName: string;
  starRating: number | null;
  status: HotelStatus;
  roomTypeCount: number;
  lowestNightlyPrice: number | null;
}

export interface AdminHotelOffer {
  id: string;
  /** yyyy-mm-dd, both ends included. */
  validFrom: string;
  validTo: string;
  nightlyPrice: number;
  terms: string | null;
  isNonRefundable: boolean;
  status: HotelOfferStatus;
}

export interface AdminRoomType {
  id: string;
  name: string;
  maxGuests: number;
  description: string | null;
  offers: AdminHotelOffer[];
}

export interface AdminHotelDetail {
  id: string;
  name: string;
  locationId: string;
  address: string | null;
  description: string | null;
  starRating: number | null;
  status: HotelStatus;
  roomTypes: AdminRoomType[];
  canEdit: boolean;
}

export interface SaveHotelInput {
  name: string;
  locationId: string;
  address: string | null;
  description: string | null;
  starRating: number | null;
  status: HotelStatus;
}

export interface SaveRoomTypeInput {
  name: string;
  maxGuests: number;
  description: string | null;
}

export interface SaveHotelOfferInput {
  validFrom: string;
  validTo: string;
  nightlyPrice: number;
  terms: string | null;
  isNonRefundable: boolean;
  status: Exclude<HotelOfferStatus, "expired">;
}
