/**
 * Pure rules of the admin hotel screens. The server (AdminHotelValidator) checks every one of them again; these
 * only map forms and warn early.
 */
import type { BadgeTone } from "@/components/ui/Badge";
import { toNumber } from "@/lib/admin/forms";
import type {
  AdminHotelDetail, AdminHotelOffer, AdminRoomType, HotelOfferStatus, HotelStatus, SaveHotelInput,
  SaveHotelOfferInput, SaveRoomTypeInput,
} from "@/types/admin-hotel";

/** Mirrors AdminHotelService.DefaultPageSize. */
export const HOTEL_PAGE_SIZE = 20;
/** Mirrors AdminHotelValidator.MaxGuests. */
export const MAX_ROOM_GUESTS = 20;
export const HOTEL_LIST_HREF = "/admin/hotels";
export const HOTEL_NEW_HREF = "/admin/hotels/new";
export const hotelEditHref = (id: string) => HOTEL_LIST_HREF + "/" + encodeURIComponent(id);
export const hotelPageCount = (total: number) => Math.max(1, Math.ceil(total / HOTEL_PAGE_SIZE));

export const HOTEL_STATUS: Record<HotelStatus, { label: string; tone: BadgeTone }> = {
  active: { label: "Đang hiển thị", tone: "success" },
  inactive: { label: "Đã ẩn", tone: "warning" },
};

export const OFFER_STATUS: Record<HotelOfferStatus, { label: string; tone: BadgeTone }> = {
  active: { label: "Đang áp dụng", tone: "success" },
  disabled: { label: "Đã tắt", tone: "neutral" },
  expired: { label: "Hết hạn", tone: "neutral" },
};

export type HotelForm = Record<keyof SaveHotelInput, string>;
export type RoomTypeForm = Record<keyof SaveRoomTypeInput, string>;
export type OfferForm = Omit<Record<keyof SaveHotelOfferInput, string>, "isNonRefundable"> & {
  isNonRefundable: boolean;
};

export const EMPTY_HOTEL_FORM: HotelForm = {
  name: "", locationId: "", address: "", description: "", starRating: "", status: "active",
};
export const EMPTY_ROOM_FORM: RoomTypeForm = { name: "", maxGuests: "2", description: "" };
export const EMPTY_OFFER_FORM: OfferForm = {
  validFrom: "", validTo: "", nightlyPrice: "", terms: "", isNonRefundable: false, status: "active",
};

export function hotelFormFrom(hotel: AdminHotelDetail): HotelForm {
  return {
    name: hotel.name, locationId: hotel.locationId, address: hotel.address ?? "",
    description: hotel.description ?? "", starRating: hotel.starRating === null ? "" : String(hotel.starRating),
    status: hotel.status,
  };
}

export function toSaveHotelInput(form: HotelForm): SaveHotelInput {
  return {
    name: form.name.trim(), locationId: form.locationId, address: form.address.trim() || null,
    description: form.description.trim() || null,
    starRating: form.starRating === "" ? null : toNumber(form.starRating), status: form.status as HotelStatus,
  };
}

export function roomFormFrom(room: AdminRoomType): RoomTypeForm {
  return { name: room.name, maxGuests: String(room.maxGuests), description: room.description ?? "" };
}

export function toSaveRoomTypeInput(form: RoomTypeForm): SaveRoomTypeInput {
  return { name: form.name.trim(), maxGuests: toNumber(form.maxGuests), description: form.description.trim() || null };
}

/** An expired row is edited as "active": staff either renew it or switch it off. */
export function offerFormFrom(offer: AdminHotelOffer): OfferForm {
  return {
    validFrom: offer.validFrom, validTo: offer.validTo, nightlyPrice: String(offer.nightlyPrice),
    terms: offer.terms ?? "", isNonRefundable: offer.isNonRefundable,
    status: offer.status === "disabled" ? "disabled" : "active",
  };
}

export function toSaveOfferInput(form: OfferForm): SaveHotelOfferInput {
  return {
    validFrom: form.validFrom, validTo: form.validTo, nightlyPrice: toNumber(form.nightlyPrice),
    terms: form.terms.trim() || null, isNonRefundable: form.isNonRefundable,
    status: form.status === "disabled" ? "disabled" : "active",
  };
}

/**
 * The first other enabled range of the room sharing a night with the form, as AdminHotelValidator.FindOverlap
 * decides it: both ends included, so 01–10 and 11–20 do not overlap. Dates compare as yyyy-mm-dd text.
 */
export function overlappingOffer(offers: AdminHotelOffer[], form: OfferForm, editedId?: string)
  : AdminHotelOffer | null {
  if (form.status === "disabled" || !form.validFrom || !form.validTo) return null;
  return [...offers].sort((a, b) => a.validFrom.localeCompare(b.validFrom))
    .find(offer => offer.id !== editedId && offer.status !== "disabled"
      && offer.validFrom <= form.validTo && form.validFrom <= offer.validTo) ?? null;
}
