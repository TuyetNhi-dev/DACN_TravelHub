import { Badge } from "@/components/ui/Badge";
import { FLIGHT_OFFER_STATUS, seatSummary } from "@/lib/admin/flight-deals";
import { CABIN_CLASSES } from "@/lib/flights/search";
import { formatCurrency, formatDateTime, formatTime } from "@/lib/format";
import type { AdminFlightOffer } from "@/types/admin-flight";

// Header cells and the phone card labels (td[data-label]) share these names.
const COLUMNS = ["Chuyến bay", "Khởi hành", "Hạng", "Giá báo", "Quỹ ghế", "Trạng thái"] as const;
const [FLIGHT, DEPART, CABIN, PRICE, SEATS, STATUS] = COLUMNS;

const cabinLabel = (value: string) => CABIN_CLASSES.find(cabin => cabin.value === value)?.label ?? value;

interface FlightOfferTableProps {
  offers: AdminFlightOffer[];
  selectedId: string | null;
  onSelect: (offerId: string) => void;
}

export function FlightOfferTable({ offers, selectedId, onSelect }: FlightOfferTableProps) {
  return (
    <div className="sh-table-wrap">
      <table className="sh-table sh-table--cards">
        <caption className="sr-only">Danh sách vé máy bay</caption>
        <thead>
          <tr>
            {COLUMNS.map(column => <th key={column}>{column}</th>)}
            <th><span className="sr-only">Thao tác</span></th>
          </tr>
        </thead>
        <tbody>
          {offers.map(offer => (
            <FlightOfferRow key={offer.id} offer={offer} selected={offer.id === selectedId} onSelect={onSelect} />
          ))}
        </tbody>
      </table>
    </div>
  );
}

interface FlightOfferRowProps {
  offer: AdminFlightOffer;
  selected: boolean;
  onSelect: (offerId: string) => void;
}

function FlightOfferRow({ offer, selected, onSelect }: FlightOfferRowProps) {
  const status = FLIGHT_OFFER_STATUS[offer.status];
  return (
    <tr aria-selected={selected}>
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
      <td>
        {offer.canEdit && (
          <button type="button" className="btn btn-ghost btn-small" onClick={() => onSelect(offer.id)}
            aria-label={`Sửa ${offer.flightNumber} ${formatDateTime(offer.departAt)}`}>Sửa</button>
        )}
      </td>
    </tr>
  );
}
