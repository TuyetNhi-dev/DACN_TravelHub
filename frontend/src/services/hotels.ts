import { apiGet } from "@/lib/api-client";
import {
  bool, invalid, isRecord, itemEnvelope, list, num, optNum, optStr, pagedListEnvelope, str, type Row,
} from "@/lib/decode";
import { stayParams } from "@/lib/hotels/stay";
import type {
  HotelAmenity, HotelDetail, HotelPolicy, HotelSummary, HouseRules, RoomType, Stay,
} from "@/types/hotel";

const RESOURCE = "khách sạn";

export function decodeHotel(row: Row): HotelSummary {
  return {
    id: str(row, "id", RESOURCE),
    name: str(row, "name", RESOURCE),
    city: str(row, "city", RESOURCE),
    address: optStr(row, "address", RESOURCE),
    starRating: optNum(row, "starRating", RESOURCE),
    description: optStr(row, "description", RESOURCE),
    referencePricePerNight: optNum(row, "referencePricePerNight", RESOURCE),
  };
}

function decodeRoomType(row: Row): RoomType {
  return {
    id: str(row, "id", RESOURCE),
    name: str(row, "name", RESOURCE),
    maxGuests: num(row, "maxGuests", RESOURCE),
    description: optStr(row, "description", RESOURCE),
    referencePricePerNight: optNum(row, "referencePricePerNight", RESOURCE),
    offerTerms: optStr(row, "offerTerms", RESOURCE),
    offerNonRefundable: bool(row, "offerNonRefundable", RESOURCE),
  };
}

function decodeAmenity(row: Row): HotelAmenity {
  return {
    code: str(row, "code", RESOURCE),
    name: str(row, "name", RESOURCE),
    category: str(row, "category", RESOURCE),
    isHighlight: bool(row, "isHighlight", RESOURCE),
    isPaid: bool(row, "isPaid", RESOURCE),
  };
}

function decodePolicy(row: Row): HotelPolicy {
  return { type: str(row, "type", RESOURCE), content: str(row, "content", RESOURCE) };
}

function decodeHouseRules(row: Row): HouseRules {
  return {
    checkInFrom: optStr(row, "checkInFrom", RESOURCE),
    checkOutUntil: optStr(row, "checkOutUntil", RESOURCE),
    policies: list(row.policies, decodePolicy, RESOURCE),
  };
}

export function decodeHotelDetail(row: Row): HotelDetail {
  return {
    hotel: isRecord(row.hotel) ? decodeHotel(row.hotel) : invalid(RESOURCE),
    roomTypes: list(row.roomTypes, decodeRoomType, RESOURCE),
    amenities: list(row.amenities, decodeAmenity, RESOURCE),
    houseRules: isRecord(row.houseRules) ? decodeHouseRules(row.houseRules) : invalid(RESOURCE),
  };
}

export async function getHotels(
  params?: { page?: number; pageSize?: number; search?: URLSearchParams },
  signal?: AbortSignal,
): Promise<{ items: HotelSummary[]; total: number }> {
  const query = new URLSearchParams(params?.search);
  if (params?.page) query.set("page", String(params.page));
  if (params?.pageSize) query.set("pageSize", String(params.pageSize));
  const qs = query.size ? "?" + query : "";
  return pagedListEnvelope(await apiGet("/api/hotels" + qs, signal), decodeHotel, RESOURCE);
}

/** With a stay, room and "from" prices are the contract prices covering every night of it; otherwise today's. */
export async function getHotel(id: string, stay?: Stay | null, signal?: AbortSignal): Promise<HotelDetail> {
  const qs = stay ? "?" + stayParams(stay) : "";
  const value = await apiGet("/api/hotels/" + encodeURIComponent(id) + qs, signal);
  return itemEnvelope(value, decodeHotelDetail, RESOURCE);
}
