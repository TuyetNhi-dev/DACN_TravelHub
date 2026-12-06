import Link from "next/link";
import { MediaFrame } from "@/components/ui/Card";
import { Icon } from "@/components/ui/Icon";
import { PriceTag } from "@/components/ui/PriceTag";
import { formatDate } from "@/lib/format";
import { getDestinationImages } from "@/lib/media";
import { tourDuration, tourHref } from "@/lib/tours/display";
import type { AssistantTourCard as Card } from "@/types/assistant";

/** Every figure here comes from the card DTO the server built from the catalogue, never from the assistant's text. */
export function AssistantTourCard({ card, onOpen }: { card: Card; onOpen: () => void }) {
  const { tour, nextDepartureDate, availableSeats } = card;
  const image = getDestinationImages(tour.destination)[0];
  return (
    <article className="assistant-tour">
      <MediaFrame image={image} sizes="240px" ratio="wide">
        <span className="assistant-tour-place"><Icon name="map" size={12} />{tour.destination}</span>
      </MediaFrame>
      <div className="assistant-tour-body">
        <h3 className="assistant-tour-title">{tour.title}</h3>
        <p className="assistant-tour-meta">
          <Icon name="clock" size={13} />{tourDuration(tour)}
        </p>
        <p className="assistant-tour-meta">
          <Icon name="calendar" size={13} />
          {nextDepartureDate ? `Khởi hành ${formatDate(nextDepartureDate)}` : "Chưa có lịch mở bán"}
        </p>
        {availableSeats !== null && (
          <p className="assistant-tour-seats"><Icon name="users" size={13} />Còn {availableSeats} chỗ</p>
        )}
        <PriceTag prefix="Giá từ" amount={tour.basePrice} unit="/ khách" />
        <Link className="assistant-tour-cta" href={tourHref(tour.id)} onClick={onOpen}
          aria-label={`Xem tour ${tour.title}`}>
          Xem tour <Icon name="arrow" size={14} />
        </Link>
      </div>
    </article>
  );
}
