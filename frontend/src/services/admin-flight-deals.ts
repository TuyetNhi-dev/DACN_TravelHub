import { apiGet, apiPost, apiPut } from "@/lib/api-client";
import { itemEnvelope, pagedListEnvelope } from "@/lib/decode";
import { decodeFlightOffer } from "@/lib/admin/flight-decode";
import { query } from "@/services/admin-catalog";
import type { Paged } from "@/types/admin";
import type { AdminFlightOffer, FlightOfferKind } from "@/types/admin-flight";
import type { CabinClass } from "@/types/flight";

const R = "vé máy bay";
const BASE = "/api/admin/flight-offers";
const id = (value: string) => encodeURIComponent(value);
const offerItem = (value: unknown) => itemEnvelope(value, decodeFlightOffer, R);

export interface FlightOfferFilter {
  originId: string;
  destinationId: string;
  /** Vietnamese departure days, yyyy-mm-dd. */
  departFrom: string;
  departTo: string;
  cabin: CabinClass | "";
  kind: FlightOfferKind;
  page: number;
}

export async function getAdminFlightOffers(filter: FlightOfferFilter, signal?: AbortSignal)
  : Promise<Paged<AdminFlightOffer>> {
  return pagedListEnvelope(await apiGet(BASE + query({ ...filter }), signal), decodeFlightOffer, R);
}

/** null removes the deal (only while no seat is sold or held). */
export async function setFlightAllotment(offerId: string, allotmentSeats: number | null): Promise<AdminFlightOffer> {
  return offerItem(await apiPut(`${BASE}/${id(offerId)}/allotment`, { allotmentSeats }));
}

export async function setFlightFeatured(offerId: string, isFeatured: boolean): Promise<AdminFlightOffer> {
  return offerItem(await apiPost(`${BASE}/${id(offerId)}/featured`, { isFeatured }));
}

export async function setFlightOfferStatus(offerId: string, status: "active" | "disabled")
  : Promise<AdminFlightOffer> {
  return offerItem(await apiPost(`${BASE}/${id(offerId)}/status`, { status }));
}
