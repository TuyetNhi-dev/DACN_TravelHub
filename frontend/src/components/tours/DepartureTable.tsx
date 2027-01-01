import { formatCurrency, formatDate } from "@/lib/format";
import { departureRunText, lunarDateLabel, departureSeatText, tripHolidayNames } from "@/lib/tours/display";
import { fareLabel, pricedDeparture, cheapestFare } from "@/lib/tours/fare-classes";
import type { TourDeparture } from "@/types/tour";

// Header cells and the phone card labels (td[data-label]) share these names.
const COLUMNS = ["Ngày đi", "Ngày về", "Điểm đón", "Người lớn", "Trẻ em", "Em bé", "Tình trạng", "Đặt"] as const;
const [DEPART, RETURN, PICKUP, ADULT, CHILD, INFANT, SEATS, PICK] = COLUMNS;

interface DepartureTableProps {
  departures: TourDeparture[];
  /** The departure filled in the booking panel; its row is marked. */
  selectedId: string | null;
  onSelect: (departureId: string) => void;
}

/** Every departure with its prices; "Chọn" fills the booking panel with that departure. */
export function DepartureTable({ departures, selectedId, onSelect }: DepartureTableProps) {
  if (departures.length === 0) return <p>Chưa có lịch khởi hành sắp tới.</p>;
  return (
    <div className="departure-table-wrap">
      <table className="departure-table sh-table--cards">
        <caption>
          Giá theo từng lịch khởi hành, số chỗ cập nhật tại thời điểm tải trang. Bấm &quot;Chọn&quot; để điền lịch
          vào khung đặt tour.
        </caption>
        <thead>
          <tr>{COLUMNS.map(column => <th key={column} scope="col">{column}</th>)}</tr>
        </thead>
        <tbody>
          {departures.map(departure => (
            <DepartureRow key={departure.id} departure={departure} selected={departure.id === selectedId}
              onSelect={onSelect} />
          ))}
        </tbody>
      </table>
    </div>
  );
}

interface DepartureRowProps {
  departure: TourDeparture;
  selected: boolean;
  onSelect: (departureId: string) => void;
}

function DepartureRow({ departure, selected, onSelect }: DepartureRowProps) {
  const holidays = tripHolidayNames(departure);
  const date = formatDate(departure.departureDate);

  return (
    <tr className={selected ? "is-selected" : undefined}>
      <td data-label={DEPART}>
        {date}
        <LunarDate iso={departure.departureDate} />
        {holidays.length > 0 && <span className="departure-holiday">Dịp {holidays.join(", ")}</span>}
        {departure.isNonRefundable && <span className="departure-holiday">Giá ưu đãi · hủy không hoàn tiền</span>}
      </td>
      <td data-label={RETURN}>
        {formatDate(departure.returnDate)}
        <LunarDate iso={departure.returnDate} />
      </td>
      <td data-label={PICKUP}>{departure.departureFrom}</td>
      <PriceCells departure={departure} />
      <td data-label={INFANT}>
        {departure.infantPrice === null ? "Không nhận" : <Price value={departure.infantPrice} />}
      </td>
      <td data-label={SEATS}>
        {departureSeatText(departure)}
        <DepartureRunNote departure={departure} />
      </td>
      <td data-label={PICK}>
        {departure.isBookable && (
          <button type="button" className={`btn ${selected ? "btn-primary" : "btn-outline"} departure-pick`}
            aria-pressed={selected} aria-label={`Chọn lịch khởi hành ${date} từ ${departure.departureFrom}`}
            onClick={() => onSelect(departure.id)}>
            {selected ? "Đã chọn" : "Chọn"}
          </button>
        )}
      </td>
    </tr>
  );
}

/** Sold by class: the cheapest class open for one guest; the booking panel prices the whole party. */
function PriceCells({ departure }: { departure: TourDeparture }) {
  const fare = cheapestFare(departure, 1);
  const priced = pricedDeparture(departure, 1);
  return (
    <>
      <td data-label={ADULT}>
        <Price value={priced.adultPrice} />
        {fare && <span className="departure-run">{fareLabel(fare)}</span>}
      </td>
      <td data-label={CHILD}><Price value={priced.childPrice ?? priced.adultPrice} /></td>
    </>
  );
}

/** A price never breaks inside the number, whatever the column width. */
function Price({ value }: { value: number }) {
  return <span className="departure-price">{formatCurrency(value)}</span>;
}

function LunarDate({ iso }: { iso: string }) {
  const label = lunarDateLabel(iso);
  return label ? <span className="departure-lunar">{label}</span> : null;
}

/** "Cần tối thiểu N khách để khởi hành" (open) or "Đảm bảo khởi hành – chuyến chắc chắn đi" (guaranteed). */
export function DepartureRunNote({ departure }: { departure: TourDeparture }) {
  const text = departureRunText(departure);
  return text ? <span className="departure-run">{text}</span> : null;
}
