"use client";

import { useEffect, useState, type FormEvent } from "react";
import { InvoiceFields } from "@/components/bookings/InvoiceFields";
import { PassengerFields } from "@/components/bookings/PassengerFields";
import { PromotionCodeField } from "@/components/bookings/PromotionCodeField";
import { TourEstimate } from "@/components/tours/TourEstimate";
import { usePromotionCode } from "@/hooks/usePromotionCode";
import { checkoutContactIssue, type AccountContact, type CheckoutDraft } from "@/lib/booking/checkout";
import { invoiceIssue } from "@/lib/booking/invoice";
import { infantBirthIssue, passengersIssue } from "@/lib/booking/rules";
import { vietnamToday } from "@/lib/format";
import { normalizePromotionCode } from "@/lib/promotions";
import { tourEstimate } from "@/lib/tours/display";
import type { TourDeparture, TravelerCounts } from "@/types/tour";
import { CheckoutContactFields } from "./CheckoutContactFields";

interface CheckoutInfoStepProps {
  tourId: string;
  departure: TourDeparture;
  counts: TravelerCounts;
  account: AccountContact;
  draft: CheckoutDraft;
  onDraftChange: (draft: CheckoutDraft) => void;
  /** Every field checked: show "Xác nhận". */
  onNext: () => void;
}

/** "Điền thông tin": travellers, contact, company invoice and promotion code. Nothing is booked yet. */
export function CheckoutInfoStep(props: CheckoutInfoStepProps) {
  const { tourId, departure, counts, account, draft, onDraftChange, onNext } = props;
  const amount = tourEstimate(departure, counts.adultCount, counts.childCount, counts.infantCount);
  const promo = usePromotionCode({ serviceType: "tour", tourId, amount }, draft.promotionCode);
  const [error, setError] = useState("");
  // An applied code joins the draft at once, so a reload keeps it.
  useEffect(() => {
    if (promo.code && promo.code !== draft.promotionCode) onDraftChange({ ...draft, promotionCode: promo.code });
  }, [promo.code, draft, onDraftChange]);

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const typedCode = normalizePromotionCode(promo.input);
    const issue = passengersIssue(draft.passengers)
      ?? infantBirthIssue(draft.passengers, departure.departureDate, vietnamToday())
      ?? checkoutContactIssue(draft.contact) ?? invoiceIssue(draft.invoice)
      ?? (typedCode && !promo.code ? "Bấm \"Áp dụng\" để dùng mã giảm giá, hoặc xóa mã." : null);
    if (issue) { setError(issue); return; }
    setError("");
    onDraftChange({ ...draft, promotionCode: promo.code ?? "" });
    onNext();
  }

  return (
    <form className="sh-form" onSubmit={handleSubmit} noValidate>
      <section className="sh-panel" aria-labelledby="checkout-travellers-title">
        <h2 id="checkout-travellers-title">Thông tin khách</h2>
        <PassengerFields passengers={draft.passengers} idPrefix="checkout-passenger" withNote
          onChange={passengers => onDraftChange({ ...draft, passengers })} />
      </section>
      <CheckoutContactFields contact={draft.contact} account={account}
        onChange={contact => onDraftChange({ ...draft, contact })} />
      <InvoiceFields form={draft.invoice} onChange={invoice => onDraftChange({ ...draft, invoice })}
        idPrefix="checkout" framed />
      <TourEstimate departure={departure} counts={counts} />
      <PromotionCodeField promo={promo} idPrefix="checkout" />
      {error && <p className="sh-error" role="alert">{error}</p>}
      <button className="btn btn-primary" type="submit">Tiếp tục: xem lại và xác nhận</button>
    </form>
  );
}
