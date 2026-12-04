"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { FieldShell } from "@/components/services/ServiceFields";
import { useSectionSave } from "@/hooks/useSectionSave";
import {
  allotmentProblem, allotmentUnchanged, MAX_ALLOTMENT, seatSummary, toAllotment,
} from "@/lib/admin/flight-deals";
import { formatDateTime } from "@/lib/format";
import { setFlightAllotment } from "@/services/admin-flight-deals";
import type { AdminFlightOffer } from "@/types/admin-flight";
import { SectionMessage } from "../tours/SectionMessage";
import { FlightDealToggles } from "./FlightDealToggles";

interface FlightDealPanelProps {
  offer: AdminFlightOffer;
  onSaved: (offer: AdminFlightOffer) => void;
  onClose: () => void;
}

/** Allotment, pinning and on/off of one quote. The price is the partner's and is not edited here. */
export function FlightDealPanel({ offer, onSaved, onClose }: FlightDealPanelProps) {
  const [seats, setSeats] = useState(offer.allotmentSeats === null ? "" : String(offer.allotmentSeats));
  const { busy, fieldErrors, message, save } = useSectionSave();
  const heading = useRef<HTMLHeadingElement>(null);
  // Opening the panel from a table row moves focus here, so keyboard users land on what they asked for.
  useEffect(() => heading.current?.focus(), []);
  const problem = allotmentProblem(offer, seats);

  async function run(action: () => Promise<AdminFlightOffer>, done: string) {
    const saved = await save(action, done);
    if (saved) onSaved(saved);
  }

  function saveAllotment(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const value = toAllotment(seats);
    void run(() => setFlightAllotment(offer.id, value), value === null ? "Đã gỡ deal." : "Đã lưu quỹ ghế.");
  }

  return (
    <form className="adm-panel" noValidate aria-busy={busy} aria-labelledby="flight-deal-title"
      onSubmit={saveAllotment}>
      <h2 id="flight-deal-title" ref={heading} tabIndex={-1}>
        {offer.flightNumber} {offer.originCode} → {offer.destinationCode} · {formatDateTime(offer.departAt)}
      </h2>
      <p className="adm-note">{seatSummary(offer)}. Ghế đang giữ cho đơn chưa thanh toán được tính là đã bán.</p>
      <FieldShell fieldKey="allotmentSeats" label="Quỹ ghế" required={false}
        hint={`1–${MAX_ALLOTMENT} ghế. Để trống để gỡ deal (chỉ khi chưa bán ghế nào).`}
        error={fieldErrors.allotmentSeats?.[0] ?? problem ?? undefined}>
        {a11y => <input {...a11y} type="number" min={Math.max(1, offer.soldSeats)} max={MAX_ALLOTMENT}
          value={seats} onChange={event => setSeats(event.target.value)} />}
      </FieldShell>
      <div className="adm-actions">
        <button type="submit" className="btn btn-primary btn-small"
          disabled={busy || problem !== null || allotmentUnchanged(offer, seats)}>
          {seats.trim() === "" ? "Gỡ deal" : "Lưu quỹ ghế"}
        </button>
        <FlightDealToggles offer={offer} busy={busy} run={run} />
        <button type="button" className="btn btn-ghost btn-small" onClick={onClose}>Đóng</button>
      </div>
      <SectionMessage message={message} />
    </form>
  );
}
