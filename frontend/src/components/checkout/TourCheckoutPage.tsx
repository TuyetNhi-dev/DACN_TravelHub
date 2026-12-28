"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { useCart } from "@/components/cart/CartProvider";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { Steps } from "@/components/ui/Steps";
import { useBookingSubmit } from "@/hooks/useBookingSubmit";
import { useCheckoutDraft } from "@/hooks/useCheckoutDraft";
import { useRequireSession } from "@/hooks/useRequireSession";
import { useResource } from "@/hooks/useResource";
import {
  checkoutHref, emptyDraft, orderContact, type AccountContact, type CheckoutChoice, type CheckoutStep,
} from "@/lib/booking/checkout";
import { toInvoiceInput } from "@/lib/booking/invoice";
import { passengersIssue, resizePassengers, trimPassengers } from "@/lib/booking/rules";
import { tourPrefillHref } from "@/lib/cart/rules";
import { tourHref } from "@/lib/tours/display";
import { pricedDeparture } from "@/lib/tours/fare-classes";
import { seatsNeeded, shortageText } from "@/lib/tours/nearby-departures";
import { createTourBooking, FARE_CLASS_CHANGED } from "@/services/bookings";
import { getTour } from "@/services/tours";
import { NearbyDepartures, SimilarTours } from "@/components/tours/NearbyDepartures";
import type { PassengerInput, PaymentPlan } from "@/types/booking";
import type { TourDeparture, TourDetail } from "@/types/tour";
import { CheckoutInfoStep } from "./CheckoutInfoStep";
import { CheckoutReview } from "./CheckoutReview";
import { CheckoutSummary } from "./CheckoutSummary";

const HTTP_CONFLICT = 409;

/** Indexes in TOUR_CHECKOUT_STEPS. */
const STEP_INDEX: Record<CheckoutStep, number> = { "thong-tin": 1, "xac-nhan": 2 };

/** /dat-tour: signed-in only (the login page brings the customer back here with the same URL). */
export function TourCheckoutPage({ choice, step }: { choice: CheckoutChoice | null; step: CheckoutStep }) {
  const { session } = useRequireSession();
  const tourId = choice?.tourId ?? null;
  const { state, retry } = useResource(session && tourId ? `tour:${tourId}` : null,
    signal => getTour(tourId ?? "", signal));
  return (
    <main id="main-content" className="container sh-page">
      <div className="sh-page-head"><h1>Đặt tour</h1></div>
      <Steps current={STEP_INDEX[step]} />
      {choice === null ? (
        <EmptyState title="Chưa chọn tour" icon="map">
          <p>Hãy chọn tour, ngày khởi hành và số khách trước.</p>
          <Link className="btn btn-primary" href="/tour">Xem các tour</Link>
        </EmptyState>
      ) : !session || state.status === "loading" ? (
        <LoadingState label="Đang tải thông tin tour…" />
      ) : state.status === "error" ? (
        <ErrorState error={state.error} onRetry={retry} backHref={tourHref(choice.tourId)} backLabel="Về trang tour" />
      ) : (
        <CheckoutFlow detail={state.data} choice={choice} step={step}
          account={{ fullName: session.user.fullName, email: session.user.email, phone: session.user.phone }} />
      )}
    </main>
  );
}

interface CheckoutFlowProps {
  detail: TourDetail;
  choice: CheckoutChoice;
  step: CheckoutStep;
  account: AccountContact;
}

function CheckoutFlow({ detail, choice, step, account }: CheckoutFlowProps) {
  const departure = detail.departures.find(item => item.id === choice.departureId);
  if (!departure) {
    return (
      <EmptyState title="Lịch khởi hành không còn nhận khách" icon="calendar">
        <p>Lịch này đã bị hủy hoặc đã qua. Vui lòng chọn ngày khác.</p>
        <Link className="btn btn-primary" href={tourHref(choice.tourId)}>Chọn ngày khác</Link>
        <SimilarTours tourId={choice.tourId} />
      </EmptyState>
    );
  }
  if (shortageText(departure, seatsNeeded(choice)) !== null) {
    return <CheckoutShortage departures={detail.departures} chosen={departure} choice={choice} />;
  }
  if (choice.infantCount > 0 && departure.infantPrice === null) {
    return (
      <EmptyState title="Lịch này chưa nhận em bé" icon="calendar">
        <p>Vui lòng chọn ngày khác có nhận em bé, hoặc bỏ em bé khỏi số khách.</p>
        <Link className="btn btn-primary" href={tourPrefillHref(choice)}>Đổi ngày hoặc số khách</Link>
      </EmptyState>
    );
  }
  // Estimates use the class this party would get now; the quote on "Xác nhận" is the server's own price.
  return <CheckoutSteps detail={detail} choice={choice} step={step} account={account}
    departure={pricedDeparture(departure, seatsNeeded(choice))} />;
}

function CheckoutSteps(props: CheckoutFlowProps & { departure: TourDeparture }) {
  const { detail, choice, step, account, departure } = props;
  const router = useRouter();
  const { draft: stored, setDraft, clear } = useCheckoutDraft(choice.tourId, () => emptyDraft(account));
  const draft = { ...stored, passengers: resizePassengers(stored.passengers, choice.adultCount,
    choice.childCount, choice.infantCount) };
  const { submit, busy, error, errorStatus, errorCode } = useBookingSubmit();
  const shortage = useShortageAfterConflict(choice, errorStatus);
  const { removeDeparture } = useCart();
  const request = { departureId: departure.id, adultCount: choice.adultCount, childCount: choice.childCount,
    infantCount: choice.infantCount, promotionCode: draft.promotionCode || null };
  const incomplete = useBackWhenIncomplete(step, draft.passengers, choice);

  function confirm(paymentPlan: PaymentPlan, fareClass: string | null) {
    void submit(async () => {
      const booking = await createTourBooking({
        ...request, passengers: trimPassengers(draft.passengers), contact: orderContact(draft.contact, account),
        invoice: toInvoiceInput(draft.invoice), paymentPlan, fareClass,
      });
      clear();
      await removeDeparture(departure.id);
      return booking;
    });
  }

  // Seats ran out between "Xác nhận" and the click: same nearby-date block as the tour page, not just an error.
  if (shortage) return <CheckoutShortage departures={shortage.departures} chosen={shortage.chosen} choice={choice} />;

  return (
    <div className="checkout-layout">
      <CheckoutSummary tour={detail.tour} images={detail.images} departure={departure} counts={choice}
        changeHref={tourPrefillHref({ ...choice })} />
      {step === "thong-tin" || incomplete ? (
        <CheckoutInfoStep tourId={detail.tour.id} departure={departure} counts={choice} account={account}
          draft={draft} onDraftChange={setDraft} onNext={() => router.push(checkoutHref(choice, "xac-nhan"))} />
      ) : (
        <CheckoutReview request={request} departure={departure} account={account} draft={draft}
          holdMinutes={detail.holdMinutes} busy={busy} error={error} editHref={checkoutHref(choice)}
          quoteKey={errorCode === FARE_CLASS_CHANGED ? error : ""} onConfirm={confirm} />
      )}
    </div>
  );
}

/**
 * The departure cannot take the party: why, and nearby dates of the same tour. Picking one reopens "Điền thông tin"
 * on that date with the same head count; the draft is kept (it is stored per tour).
 */
function CheckoutShortage({ departures, chosen, choice }: {
  departures: TourDeparture[]; chosen: TourDeparture; choice: CheckoutChoice;
}) {
  const router = useRouter();
  return (
    <section className="sh-panel checkout-shortage" aria-labelledby="checkout-shortage-title">
      <h2 id="checkout-shortage-title">Chọn ngày khác</h2>
      <NearbyDepartures tourId={choice.tourId} departures={departures} chosen={chosen} seats={seatsNeeded(choice)}
        onPick={departureId => router.replace(checkoutHref({ ...choice, departureId }))} />
      <Link className="btn btn-outline" href={tourPrefillHref(choice)}>Đổi ngày hoặc số khách trên trang tour</Link>
    </section>
  );
}

/** "Xác nhận" opened without the travellers filled in (new tab, cleared storage): back to "Điền thông tin". */
function useBackWhenIncomplete(step: CheckoutStep, passengers: PassengerInput[], choice: CheckoutChoice): boolean {
  const router = useRouter();
  const incomplete = step === "xac-nhan" && passengersIssue(passengers) !== null;
  useEffect(() => {
    if (incomplete) router.replace(checkoutHref(choice));
  }, [incomplete, router, choice]);
  return incomplete;
}

/**
 * After a 409 on "Xác nhận & thanh toán", reads the tour again (the server's current seats). Returns the departures
 * when the chosen one can no longer take the party; null otherwise (e.g. the 409 was the promotion running out).
 */
function useShortageAfterConflict(choice: CheckoutChoice, errorStatus: number | null):
  { departures: TourDeparture[]; chosen: TourDeparture } | null {
  const tourId = choice.tourId;
  const [fresh, setFresh] = useState<TourDeparture[] | null>(null);
  useEffect(() => {
    if (errorStatus !== HTTP_CONFLICT) return;
    let live = true;
    getTour(tourId).then(
      detail => { if (live) setFresh(detail.departures); },
      // The 409 message is already on screen; without fresh seats there is just no suggestion block.
      () => { if (live) setFresh(null); });
    return () => { live = false; };
  }, [tourId, errorStatus]);
  const chosen = fresh?.find(item => item.id === choice.departureId);
  return fresh && chosen && shortageText(chosen, seatsNeeded(choice)) !== null ? { departures: fresh, chosen } : null;
}

