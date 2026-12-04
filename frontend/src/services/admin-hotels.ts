import { apiGet, apiPost, apiPut } from "@/lib/api-client";
import { itemEnvelope, pagedListEnvelope } from "@/lib/decode";
import { decodeHotelDetail, decodeHotelSummary } from "@/lib/admin/hotel-decode";
import { query } from "@/services/admin-catalog";
import type { Paged } from "@/types/admin";
import type {
  AdminHotelDetail, AdminHotelSummary, HotelStatus, SaveHotelInput, SaveHotelOfferInput, SaveRoomTypeInput,
} from "@/types/admin-hotel";

const R = "khách sạn";
const BASE = "/api/admin/hotels";
const id = (value: string) => encodeURIComponent(value);
const hotelItem = (value: unknown) => itemEnvelope(value, decodeHotelDetail, R);

export interface HotelFilter {
  query: string;
  status: HotelStatus | "";
  page: number;
}

export async function getAdminHotels(filter: HotelFilter, signal?: AbortSignal): Promise<Paged<AdminHotelSummary>> {
  const url = BASE + query({ ...filter, query: filter.query.trim() });
  return pagedListEnvelope(await apiGet(url, signal), decodeHotelSummary, R);
}

export async function getAdminHotel(hotelId: string, signal?: AbortSignal): Promise<AdminHotelDetail> {
  return hotelItem(await apiGet(`${BASE}/${id(hotelId)}`, signal));
}

export async function createHotel(input: SaveHotelInput): Promise<AdminHotelDetail> {
  return hotelItem(await apiPost(BASE, input));
}

export async function updateHotel(hotelId: string, input: SaveHotelInput): Promise<AdminHotelDetail> {
  return hotelItem(await apiPut(`${BASE}/${id(hotelId)}`, input));
}

export async function createRoomType(hotelId: string, input: SaveRoomTypeInput): Promise<AdminHotelDetail> {
  return hotelItem(await apiPost(`${BASE}/${id(hotelId)}/room-types`, input));
}

export async function updateRoomType(hotelId: string, roomTypeId: string, input: SaveRoomTypeInput)
  : Promise<AdminHotelDetail> {
  return hotelItem(await apiPut(`${BASE}/${id(hotelId)}/room-types/${id(roomTypeId)}`, input));
}

/** Creates a price range when `offerId` is absent, otherwise updates that range. */
export async function saveHotelOffer(hotelId: string, roomTypeId: string, input: SaveHotelOfferInput,
  offerId?: string): Promise<AdminHotelDetail> {
  const offers = `${BASE}/${id(hotelId)}/room-types/${id(roomTypeId)}/offers`;
  return hotelItem(offerId ? await apiPut(`${offers}/${id(offerId)}`, input) : await apiPost(offers, input));
}
