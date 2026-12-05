import { Badge } from "@/components/ui/Badge";
import { FLIGHT_OFFER_STATUS, seatSummary } from "@/lib/admin/flight-deals";
import { CABIN_CLASSES } from "@/lib/flights/search";
import { formatCurrency, formatDateTime, formatTime } from "@/lib/format";
import type { AdminFlightOffer } from "@/types/admin-flight";

// Header cells and the phone card labels (td[data-label]) share these names.
const COLUMNS = ["Chuyến bay", "Khởi hành", "Hạng", "Giá báo", "Quỹ ghế", "Trạng thái", "Thao tác"] as const;
const [FLIGHT, DEPART, CABIN, PRICE, SEATS, STATUS, ACTIONS] = COLUMNS;

const cabinLabel = (value: string) => CABIN_CLASSES.find(cabin => cabin.value === value)?.label ?? value;

interface FlightOfferTableProps {
  offers: AdminFlightOffer[];
  onSelect: (offerId: string) => void;
}

/** The "Thao tác" column only shows to those who may edit (nationwide managers); others just read. */
export function FlightOfferTable({ offers, onSelect }: FlightOfferTableProps) {
  const editable = offers.some(offer => offer.canEdit);
  return (
    <div className="sh-table-wrap">
      <table className="sh-table sh-table--cards">
        <caption className="sr-only">Danh sách vé máy bay</caption>
        <thead>
          <tr>{(editable ? COLUMNS : COLUMNS.slice(0, -1)).map(column => <th key={column}>{column}</th>)}</tr>
        </thead>
        <tbody>
          {offers.map(offer => (
            <FlightOfferRow key={offer.id} offer={offer} onSelect={onSelect} />
          ))}
        </tbody>
      </table>
    </div>
  );
}

interface FlightOfferRowProps {
  offer: AdminFlightOffer;
  onSelect: (offerId: string) => void;
}

function FlightOfferRow({ offer, onSelect }: FlightOfferRowProps) {
  const status = FLIGHT_OFFER_STATUS[offer.status];
  return (
    <tr>
      <td data-label={FLIGHT}>
        {offer.originCode} → {offer.destinationCode}
        <small>{offer.airline} · {offer.flightNumber}</small>
      </td>
      <td data-label={DEPART}>
        {formatDateTime(offer.departAt)}<small>đến {formatTime(offer.arriveAt)}</small>
      </td>
      <td data-label={CABIN}>{cabinLabel(offer.cabinClass)}</td>
      <td data-label={PRICE}>{formatCurrency(offer.quotedPrice)}</td>
      <td data-label={SEATS}>
        {seatSummary(offer)}
        {offer.isFeatured && <Badge tone="brand">Nổi bật</Badge>}
      </td>
      <td data-label={STATUS}><Badge tone={status.tone}>{status.label}</Badge></td>
      {offer.canEdit && (
        <td data-label={ACTIONS}>
          <button type="button" className="btn btn-ghost btn-small" onClick={() => onSelect(offer.id)}
            aria-label={`Sửa ${offer.flightNumber} ${formatDateTime(offer.departAt)}`}>Sửa</button>
        </td>
      )}
    </tr>
  );
}
