"use client";

import { setFlightFeatured, setFlightOfferStatus } from "@/services/admin-flight-deals";
import type { AdminFlightOffer } from "@/types/admin-flight";

interface FlightDealTogglesProps {
  offer: AdminFlightOffer;
  busy: boolean;
  /** Saves through the panel, so both buttons share its busy state and result line. */
  run: (action: () => Promise<AdminFlightOffer>, done: string) => Promise<void>;
}

/** Pin to the top of "Săn vé rẻ", and switch the quote off (no new orders) or back on. */
export function FlightDealToggles({ offer, busy, run }: FlightDealTogglesProps) {
  const disabled = offer.status === "disabled";
  return <>
    <button type="button" className="btn btn-outline btn-small" disabled={busy}
      onClick={() => void run(() => setFlightFeatured(offer.id, !offer.isFeatured),
        offer.isFeatured ? "Đã bỏ ghim." : "Đã ghim nổi bật.")}>
      {offer.isFeatured ? "Bỏ ghim nổi bật" : "Ghim nổi bật"}
    </button>
    <button type="button" className="btn btn-outline btn-small" disabled={busy}
      onClick={() => void run(() => setFlightOfferStatus(offer.id, disabled ? "active" : "disabled"),
        disabled ? "Đã bật lại báo giá." : "Đã tắt báo giá, khách không đặt được nữa.")}>
      {disabled ? "Bật lại" : "Tắt báo giá"}
    </button>
  </>;
}
