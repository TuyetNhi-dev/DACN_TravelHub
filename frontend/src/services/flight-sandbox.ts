import { apiGet } from "@/lib/api-client";
import { itemEnvelope, list, num, str, type Row } from "@/lib/decode";
import type {
  DuffelSandboxOffer, DuffelSandboxSearchResult, DuffelSandboxSegment, DuffelSandboxSlice,
} from "@/types/flight-sandbox";
import type { CabinClass } from "@/types/flight";

const RESOURCE = "chuyến bay thử nghiệm";

function decodeSegment(row: Row): DuffelSandboxSegment {
  return {
    airline: str(row, "airline", RESOURCE),
    flightNumber: str(row, "flightNumber", RESOURCE),
    originCode: str(row, "originCode", RESOURCE),
    originName: str(row, "originName", RESOURCE),
    destinationCode: str(row, "destinationCode", RESOURCE),
    destinationName: str(row, "destinationName", RESOURCE),
    departingAt: str(row, "departingAt", RESOURCE),
    arrivingAt: str(row, "arrivingAt", RESOURCE),
  };
}

function decodeSlice(row: Row): DuffelSandboxSlice {
  return {
    originCode: str(row, "originCode", RESOURCE),
    originName: str(row, "originName", RESOURCE),
    destinationCode: str(row, "destinationCode", RESOURCE),
    destinationName: str(row, "destinationName", RESOURCE),
    segments: list(row.segments, decodeSegment, RESOURCE),
  };
}

function decodeOffer(row: Row): DuffelSandboxOffer {
  return {
    offerId: str(row, "offerId", RESOURCE),
    airline: str(row, "airline", RESOURCE),
    totalAmount: num(row, "totalAmount", RESOURCE),
    currency: str(row, "currency", RESOURCE),
    slices: list(row.slices, decodeSlice, RESOURCE),
  };
}

function decodeResult(row: Row): DuffelSandboxSearchResult {
  return {
    isTestMode: row.isTestMode === true,
    notice: str(row, "notice", RESOURCE),
    offers: list(row.offers, decodeOffer, RESOURCE),
  };
}

export async function searchDuffelSandbox(input: {
  from: string;
  to: string;
  date: string;
  returnDate?: string;
  cabin: CabinClass;
  passengers: number;
}): Promise<DuffelSandboxSearchResult> {
  const params = new URLSearchParams({
    from: input.from,
    to: input.to,
    date: input.date,
    cabin: input.cabin,
    passengers: String(input.passengers),
  });
  if (input.returnDate) params.set("returnDate", input.returnDate);
  return itemEnvelope(await apiGet(`/api/flights/sandbox/search?${params}`), decodeResult, RESOURCE);
}
