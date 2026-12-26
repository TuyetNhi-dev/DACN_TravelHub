"use client";

import Link from "next/link";
import { useState } from "react";
import { SectionMessage, type SectionMessageValue } from "@/components/admin/tours/SectionMessage";
import { Badge } from "@/components/ui/Badge";
import { ApiError } from "@/lib/api-client";
import {
  departureCancelWarning, isEditable, manifestHref, seatSummary, statusToggleFor, type StatusToggle,
} from "@/lib/admin/departures";
import { DEPARTURE_STATUS } from "@/lib/admin/labels";
import { tourEditHref } from "@/lib/admin/tours";
import { formatCurrency, formatDate, vietnamToday } from "@/lib/format";
import { setDepartureStatus } from "@/services/admin-catalog";
import type { AdminDeparture } from "@/types/admin-catalog";
import { ForecastCell } from "./ForecastCell";

interface TableProps {
  departures: AdminDeparture[];
  onEdit: (departure: AdminDeparture) => void;
  onChanged: (departure: AdminDeparture) => void;
}

// Header cells and the phone card labels (td[data-label]) share these names.
const COLUMNS = ["Ngày đi – về", "Tour", "Khởi hành từ", "Chỗ", "Dự báo", "Giá", "Trạng thái", "Thao tác"] as const;
const [DATES, TOUR, FROM, SEATS, FORECAST, PRICE, STATUS, ACTIONS] = COLUMNS;

export function DepartureTable({ departures, onEdit, onChanged }: TableProps) {
  const [busyId, setBusyId] = useState<string | null>(null);
  const [message, setMessage] = useState<SectionMessageValue>(null);
  const today = vietnamToday();

  async function toggle(departure: AdminDeparture, action: StatusToggle) {
    const reason = action.needsReason ? askReason(departure, action) : null;
    if (action.needsReason && !reason) return;
    setBusyId(departure.id);
    setMessage(null);
    try {
      onChanged(await setDepartureStatus(departure.id, action.status, reason));
      setMessage({ kind: "success", text: `${action.label} lịch ${formatDate(departure.departureDate)}.` });
    } catch (error) {
      if (!(error instanceof ApiError)) throw error;
      setMessage({ kind: "error", text: error.message });
    } finally {
      setBusyId(null);
    }
  }

  return (
    <>
      <SectionMessage message={message} />
      <div className="sh-table-wrap">
        <table className="sh-table sh-table--cards">
          <caption className="sr-only">Danh sách lịch khởi hành</caption>
          <thead><tr>{COLUMNS.map(column => <th key={column}>{column}</th>)}</tr></thead>
          <tbody>
            {departures.map(departure => (
              <DepartureRow key={departure.id} departure={departure} actions={statusToggleFor(departure, today)}
                busy={busyId === departure.id} onEdit={onEdit} onToggle={action => void toggle(departure, action)} />
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}

function askReason(departure: AdminDeparture, action: StatusToggle): string | null {
  if (action.status === "guaranteed") {
    return window.prompt(`Chưa đủ ${departure.minGuests} khách đã thanh toán. `
      + "Nhập lý do vẫn đảm bảo khởi hành (5–500 ký tự):")?.trim() || null;
  }
  if (!window.confirm(departureCancelWarning(departure))) return null;
  return window.prompt("Nhập lý do hủy chuyến:")?.trim() || null;
}

interface RowProps {
  departure: AdminDeparture;
  actions: StatusToggle[];
  busy: boolean;
  onEdit: (departure: AdminDeparture) => void;
  onToggle: (action: StatusToggle) => void;
}

function DepartureRow({ departure, actions, busy, onEdit, onToggle }: RowProps) {
  const seats = seatSummary(departure);
  const status = DEPARTURE_STATUS[departure.status];
  return (
    <tr>
      <td data-label={DATES}>
        {formatDate(departure.departureDate)}<small>về {formatDate(departure.returnDate)}</small>
      </td>
      <td data-label={TOUR}>
        <Link href={tourEditHref(departure.tourId)}>{departure.tourCode}</Link>
        <small>{departure.tourTitle}</small>
      </td>
      <td data-label={FROM}>{departure.departureFrom}<small>{departure.branchName}</small></td>
      <td data-label={SEATS}>
        {seats.text}
        {seats.belowMinimum && <small className="adm-warn">Chưa đủ {departure.minGuests} khách tối thiểu</small>}
      </td>
      <td data-label={FORECAST}><ForecastCell departure={departure} /></td>
      <td data-label={PRICE}><DeparturePrices departure={departure} /></td>
      <td data-label={STATUS}><Badge tone={status.tone}>{status.label}</Badge></td>
      <td data-label={ACTIONS}>
        <div className="adm-actions">
          <Link className="btn btn-ghost btn-small" href={manifestHref(departure.id)}>Danh sách đoàn</Link>
          {departure.canEdit && isEditable(departure) && (
            <button type="button" className="btn btn-outline btn-small" onClick={() => onEdit(departure)}>Sửa</button>
          )}
          {departure.canEdit && actions.map(action => <button key={action.status} type="button"
            className={action.status === "cancelled" ? "btn btn-ghost btn-small adm-action-danger" :
              "btn btn-ghost btn-small"}
            disabled={busy} onClick={() => onToggle(action)}>{busy ? "Đang lưu…" : action.label}</button>)}
        </div>
      </td>
    </tr>
  );
}

function DeparturePrices({ departure }: { departure: AdminDeparture }) {
  return (
    <>
      {formatCurrency(departure.adultPrice)}
      <small>Trẻ em: {formatCurrency(departure.childPrice ?? departure.adultPrice)}</small>
      <small>Em bé: {departure.infantPrice === null ? "không nhận" : formatCurrency(departure.infantPrice)}</small>
      {departure.isNonRefundable && <small className="adm-warn">Giá ưu đãi · hủy không hoàn tiền</small>}
    </>
  );
}
