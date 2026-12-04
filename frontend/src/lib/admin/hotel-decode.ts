/** Runtime decoders for /api/admin/hotels (see lib/decode.ts for why every response is checked). */
import { bool, invalid, isoDate, list, num, optNum, optStr, str, type Row } from "@/lib/decode";
import type {
  AdminHotelDetail, AdminHotelOffer, AdminHotelSummary, AdminRoomType, HotelOfferStatus, HotelStatus,
} from "@/types/admin-hotel";

const R = "khách sạn";
const HOTEL_STATUSES: readonly HotelStatus[] = ["active", "inactive"];
const OFFER_STATUSES: readonly HotelOfferStatus[] = ["active", "disabled", "expired"];

/** An unknown status would break the badge lookup, so it fails like any other contract drift. */
function oneOf<T extends string>(row: Row, key: string, allowed: readonly T[]): T {
  const value = str(row, key, R);
  return (allowed as readonly string[]).includes(value) ? value as T : invalid(R);
}

export function decodeHotelSummary(r: Row): AdminHotelSummary {
  return {
    id: str(r, "id", R), name: str(r, "name", R), locationName: str(r, "locationName", R),
    starRating: optNum(r, "starRating", R), status: oneOf(r, "status", HOTEL_STATUSES),
    roomTypeCount: num(r, "roomTypeCount", R), lowestNightlyPrice: optNum(r, "lowestNightlyPrice", R),
  };
}

const offer = (r: Row): AdminHotelOffer => ({
  id: str(r, "id", R), validFrom: isoDate(r, "validFrom", R), validTo: isoDate(r, "validTo", R),
  nightlyPrice: num(r, "nightlyPrice", R), terms: optStr(r, "terms", R),
  isNonRefundable: bool(r, "isNonRefundable", R), status: oneOf(r, "status", OFFER_STATUSES),
});

const roomType = (r: Row): AdminRoomType => ({
  id: str(r, "id", R), name: str(r, "name", R), maxGuests: num(r, "maxGuests", R),
  description: optStr(r, "description", R), offers: list(r.offers, offer, R),
});

export function decodeHotelDetail(r: Row): AdminHotelDetail {
  return {
    id: str(r, "id", R), name: str(r, "name", R), locationId: str(r, "locationId", R),
    address: optStr(r, "address", R), description: optStr(r, "description", R),
    starRating: optNum(r, "starRating", R), status: oneOf(r, "status", HOTEL_STATUSES),
    roomTypes: list(r.roomTypes, roomType, R), canEdit: bool(r, "canEdit", R),
  };
}
