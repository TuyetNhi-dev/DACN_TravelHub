"use client";

import { useRef, useState, type Ref } from "react";
import { useRouter } from "next/navigation";
import { Breadcrumb } from "@/components/ui/Breadcrumb";
import { Gallery } from "@/components/ui/Gallery";
import { Icon } from "@/components/ui/Icon";
import { QuoteNotice } from "@/components/ui/QuoteNotice";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { useStayPricedHotel } from "@/hooks/useStayPricedHotel";
import { formatCurrency } from "@/lib/format";
import { roomIssue, stayParams, validateStay } from "@/lib/hotels/stay";
import { getHotelImages } from "@/lib/media";
import { getHotel } from "@/services/hotels";
import type { HotelDetail, HotelSummary, RoomType, Stay } from "@/types/hotel";
import { HotelFacilities } from "./HotelFacilities";
import { HotelHouseRules } from "./HotelHouseRules";
import { HotelOverview } from "./HotelOverview";
import { NearbyTours } from "./NearbyTours";
import { RoomTypeCard } from "./RoomTypeCard";
import { StayFields } from "./StayFields";

export function HotelDetailPage({ hotelId, initialStay }: { hotelId: string; initialStay: Stay }) {
  // A stay already in the past (an old link) would be refused; the page then prices for today, as before.
  const pricedStay = validateStay(initialStay) === null ? initialStay : null;
  const { state, retry } = useResource(`hotel:${hotelId}?${pricedStay ? stayParams(pricedStay) : ""}`,
    signal => getHotel(hotelId, pricedStay, signal));
  return (
    <main id="main-content" className="sh-hotels">
      <div className="container sh-hotel-body">
        {state.status === "loading" && <LoadingState label="Đang tải thông tin khách sạn…" />}
        {state.status === "error" && (
          <ErrorState error={state.error} onRetry={retry} backHref="/khach-san" backLabel="Danh sách khách sạn" />
        )}
        {state.status === "ready" && <HotelDetailContent detail={state.data} initialStay={initialStay} />}
      </div>
    </main>
  );
}

const SECTIONS = [
  { id: "hotel-overview", label: "Tổng quan" },
  { id: "hotel-rooms", label: "Phòng" },
  { id: "hotel-facilities", label: "Tiện nghi" },
  { id: "hotel-rules", label: "Chính sách" },
];

function HotelDetailContent({ detail, initialStay }: { detail: HotelDetail; initialStay: Stay }) {
  const { amenities, houseRules } = detail;
  const router = useRouter();
  const [stay, setStay] = useState(initialStay);
  const priced = useStayPricedHotel(detail.hotel.id, stay, detail, initialStay);
  const { hotel, roomTypes } = priced.detail;
  const [error, setError] = useState<string | null>(null);
  const stayPanel = useRef<HTMLElement>(null);

  function selectRoom(room: RoomType) {
    const issue = priced.updating ? "Đang cập nhật giá cho ngày đã chọn, vui lòng chờ." : roomIssue(room, stay);
    setError(issue);
    if (issue) { stayPanel.current?.querySelector("input")?.focus(); return; }
    const params = stayParams(stay);
    params.set("roomType", room.id);
    router.push(`/khach-san/${encodeURIComponent(hotel.id)}/dat-phong?${params}`);
  }

  return (
    <>
      <Breadcrumb items={[{ label: "Khách sạn", href: "/khach-san?" + stayParams(stay) }, { label: hotel.name }]} />
      <HotelTitle hotel={hotel} />
      <div className="sh-hotel-detail-layout">
        <div className="sh-hotel-detail-content">
          <nav className="hotel-section-nav" aria-label="Các phần của trang">
            {SECTIONS.map(section => <a key={section.id} href={"#" + section.id}>{section.label}</a>)}
          </nav>
          <HotelOverview hotel={hotel} amenities={amenities} houseRules={houseRules} />
          <RoomsSection rooms={roomTypes} stay={stay} onSelect={selectRoom} updating={priced.updating}
            failed={priced.failed} />
          <HotelFacilities amenities={amenities} />
          <HotelHouseRules rules={houseRules} />
          <NearbyTours city={hotel.city} />
        </div>
        <StayPanel ref={stayPanel} stay={stay} error={error}
          onChange={value => { setStay(value); setError(null); }} />
      </div>
    </>
  );
}

/** Name, stars, address and starting price, then the gallery. */
function HotelTitle({ hotel }: { hotel: HotelSummary }) {
  return (
    <>
      <div className="sh-hotel-detail-title">
        <div>
          {hotel.starRating !== null && <span className="sh-hotel-badge">{hotel.starRating} sao</span>}
          <h1>{hotel.name}</h1>
          <p><Icon name="map" size={17} />{hotel.address ?? hotel.city}</p>
        </div>
        <div className="detail-price">
          <small>Giá hợp đồng từ</small>
          <strong>{formatCurrency(hotel.referencePricePerNight)}</strong>
          <span>/ đêm</span>
        </div>
      </div>
      <figure className="sh-hotel-gallery">
        <Gallery images={getHotelImages(hotel)} title={hotel.name} />
        <figcaption>Ảnh minh họa khu nghỉ, phòng và thành phố; đối tác chưa gửi ảnh riêng của khách sạn.</figcaption>
      </figure>
    </>
  );
}

interface StayPanelProps {
  ref: Ref<HTMLElement>;
  stay: Stay;
  error: string | null;
  onChange: (stay: Stay) => void;
}

/** The dates every room card prices against; a room picked with bad dates focuses this panel. */
function StayPanel({ ref, stay, error, onChange }: StayPanelProps) {
  return (
    <aside className="sh-hotel-panel sh-hotel-stay" ref={ref} aria-label="Lịch lưu trú">
      <span className="kicker">LỊCH LƯU TRÚ</span>
      <h2>Bạn dự định nghỉ khi nào?</h2>
      <StayFields stay={stay} onChange={onChange} />
      {error && <p className="sh-hotel-error" role="alert">{error}</p>}
      <p className="sh-hotel-caption">Tạm tính = giá/đêm × số đêm × số phòng. Đối tác xác nhận giá cuối cùng.</p>
    </aside>
  );
}

interface RoomsSectionProps {
  rooms: RoomType[];
  stay: Stay;
  onSelect: (room: RoomType) => void;
  /** Prices are being reloaded for a stay just changed on the page. */
  updating: boolean;
  failed: boolean;
}

function RoomsSection({ rooms, stay, onSelect, updating, failed }: RoomsSectionProps) {
  return (
    <section id="hotel-rooms" className="sh-hotel-panel" aria-busy={updating}>
      <h2>Chọn loại phòng</h2>
      <QuoteNotice service="hotel" />
      <p className="sh-hotel-caption" role="status">
        {updating ? "Đang cập nhật giá cho ngày đã chọn…"
          : failed ? "Chưa cập nhật được giá cho ngày đã chọn; giá dưới đây có thể khác khi đặt." : ""}
      </p>
      {rooms.length === 0
        ? <EmptyState title="Khách sạn chưa có loại phòng mở bán" />
        : rooms.map(room => <RoomTypeCard key={room.id} room={room} stay={stay} onSelect={onSelect} />)}
    </section>
  );
}
