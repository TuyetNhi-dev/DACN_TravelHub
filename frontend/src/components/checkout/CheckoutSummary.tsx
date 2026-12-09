import Image from "next/image";
import Link from "next/link";
import { travelersLabel } from "@/lib/cart/rules";
import { formatDate } from "@/lib/format";
import { getTourImages } from "@/lib/media";
import type { TourDeparture, TourImage, TourSummary, TravelerCounts } from "@/types/tour";

interface CheckoutSummaryProps {
  tour: TourSummary;
  images: TourImage[];
  departure: TourDeparture;
  counts: TravelerCounts;
  /** Back to the tour page with this choice filled in. */
  changeHref: string;
}

/** The tour being booked, with "Đổi" back to the tour page to pick another date or head count. */
export function CheckoutSummary({ tour, images, departure, counts, changeHref }: CheckoutSummaryProps) {
  const cover = getTourImages(tour, images)[0];
  return (
    <section className="sh-panel checkout-summary" aria-labelledby="checkout-summary-title">
      {cover && (
        <div className="checkout-summary-image">
          <Image src={cover.src} alt="" fill sizes="(max-width: 640px) 100vw, 160px" />
        </div>
      )}
      <div>
        <h2 id="checkout-summary-title">{tour.title}</h2>
        <dl className="contact-list">
          <div>
            <dt>Ngày đi – về</dt>
            <dd>{formatDate(departure.departureDate)} – {formatDate(departure.returnDate)}</dd>
          </div>
          <div><dt>Nơi khởi hành</dt><dd>{departure.departureFrom}</dd></div>
          <div><dt>Số khách</dt><dd>{travelersLabel(counts)}</dd></div>
        </dl>
        <Link className="btn btn-outline btn-small" href={changeHref}>
          Đổi ngày hoặc số khách
        </Link>
      </div>
    </section>
  );
}
