"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect } from "react";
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
import { createTourBooking } from "@/services/bookings";
import { getTour } from "@/services/tours";
import type { TourDeparture, TourDetail } from "@/types/tour";
import { CheckoutInfoStep } from "./CheckoutInfoStep";
import { CheckoutReview } from "./CheckoutReview";
import { CheckoutSummary } from "./CheckoutSummary";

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
  const departure = detail.departures.find(item => item.id === choice.departureId && item.isBookable);
  if (!departure) {
    return (
      <EmptyState title="Lịch khởi hành không còn nhận khách" icon="calendar">
        <p>Lịch này đã đóng hoặc hết chỗ. Vui lòng chọn ngày khác.</p>
        <Link className="btn btn-primary" href={tourHref(choice.tourId)}>Chọn ngày khác</Link>
      </EmptyState>
    );
  }
  if (choice.infantCount > 0 && departure.infantPrice === null) {
    return (
      <EmptyState title="Lịch này chưa nhận em bé" icon="calendar">
        <p>Vui lòng chọn ngày khác có nhận em bé, hoặc bỏ em bé khỏi số khách.</p>
        <Link className="btn btn-primary" href={tourPrefillHref(choice)}>Đổi ngày hoặc số khách</Link>
      </EmptyState>
    );
  }
  return <CheckoutSteps detail={detail} choice={choice} step={step} account={account} departure={departure} />;
}

function CheckoutSteps(props: CheckoutFlowProps & { departure: TourDeparture }) {
  const { detail, choice, step, account, departure } = props;
  const router = useRouter();
  const { draft: stored, setDraft, clear } = useCheckoutDraft(choice.departureId, () => emptyDraft(account));
  const draft = { ...stored, passengers: resizePassengers(stored.passengers, choice.adultCount,
    choice.childCount, choice.infantCount) };
  const { submit, busy, error } = useBookingSubmit();
  const { removeDeparture } = useCart();
  const request = { departureId: departure.id, adultCount: choice.adultCount, childCount: choice.childCount,
    infantCount: choice.infantCount, promotionCode: draft.promotionCode || null };
  // "Xác nhận" opened without the travellers filled in (new tab, cleared storage): back to "Điền thông tin".
  const incomplete = step === "xac-nhan" && passengersIssue(draft.passengers) !== null;
  useEffect(() => {
    if (incomplete) router.replace(checkoutHref(choice));
  }, [incomplete, router, choice]);

  function confirm() {
    void submit(async () => {
      const booking = await createTourBooking({
        ...request, passengers: trimPassengers(draft.passengers), contact: orderContact(draft.contact, account),
        invoice: toInvoiceInput(draft.invoice),
      });
      clear();
      await removeDeparture(departure.id);
      return booking;
    });
  }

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
          onConfirm={confirm} />
      )}
    </div>
  );
}
