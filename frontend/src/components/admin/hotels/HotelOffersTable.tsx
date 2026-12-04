import { Badge } from "@/components/ui/Badge";
import { OFFER_STATUS } from "@/lib/admin/hotels";
import { formatCurrency, formatDate } from "@/lib/format";
import type { AdminRoomType } from "@/types/admin-hotel";

// Header cells and the phone card labels (td[data-label]) share these names.
const COLUMNS = ["Khoảng ngày", "Giá mỗi đêm", "Điều kiện", "Trạng thái", "Thao tác"] as const;
const [RANGE, PRICE, TERMS, STATUS, ACTIONS] = COLUMNS;

interface HotelOffersTableProps {
  room: AdminRoomType;
  canEdit: boolean;
  onEdit: (offerId: string) => void;
}

/** Contract prices of one room type, oldest range first (the order the API returns). */
export function HotelOffersTable({ room, canEdit, onEdit }: HotelOffersTableProps) {
  if (room.offers.length === 0) return <p className="adm-note">Loại phòng này chưa có giá hợp đồng.</p>;
  return (
    <div className="sh-table-wrap">
      <table className="sh-table sh-table--cards">
        <caption className="sr-only">Giá hợp đồng của {room.name}</caption>
        <thead>
          <tr>
            {(canEdit ? COLUMNS : COLUMNS.slice(0, -1)).map(column => <th key={column}>{column}</th>)}
          </tr>
        </thead>
        <tbody>
          {room.offers.map(offer => (
            <tr key={offer.id}>
              <td data-label={RANGE}>{formatDate(offer.validFrom)} – {formatDate(offer.validTo)}</td>
              <td data-label={PRICE}>{formatCurrency(offer.nightlyPrice)}</td>
              <td data-label={TERMS}>
                {offer.isNonRefundable && <Badge tone="warning">Không hoàn hủy</Badge>}
                {offer.terms ? <small>{offer.terms}</small> : !offer.isNonRefundable && "—"}
              </td>
              <td data-label={STATUS}>
                <Badge tone={OFFER_STATUS[offer.status].tone}>{OFFER_STATUS[offer.status].label}</Badge>
              </td>
              {canEdit && (
                <td data-label={ACTIONS}>
                  <button type="button" className="btn btn-ghost btn-small" onClick={() => onEdit(offer.id)}
                    aria-label={`Sửa giá ${formatDate(offer.validFrom)} – ${formatDate(offer.validTo)}`}>
                    Sửa
                  </button>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
