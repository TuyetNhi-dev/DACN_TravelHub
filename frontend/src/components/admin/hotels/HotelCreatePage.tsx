"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { Breadcrumb } from "@/components/ui/Breadcrumb";
import { ButtonLink } from "@/components/ui/Button";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { useSectionSave } from "@/hooks/useSectionSave";
import { EMPTY_HOTEL_FORM, HOTEL_LIST_HREF, hotelEditHref, toSaveHotelInput, type HotelForm } from "@/lib/admin/hotels";
import { getAdminLookups } from "@/services/admin-catalog";
import { createHotel } from "@/services/admin-hotels";
import type { Lookup } from "@/types/admin";
import { SectionMessage } from "../tours/SectionMessage";
import { useAdmin } from "../shell/AdminProvider";
import { HotelAccessDenied } from "./HotelAccessDenied";
import { HotelInfoFields } from "./HotelInfoFields";

export function HotelCreatePage() {
  const { context } = useAdmin();
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head">
        <Breadcrumb items={[{ label: "Khách sạn", href: HOTEL_LIST_HREF }, { label: "Thêm khách sạn" }]} />
        <h1>Thêm khách sạn</h1>
        <p>Sau khi tạo, thêm loại phòng và giá hợp đồng theo khoảng ngày.</p>
      </div>
      {context.capabilities.manageNationwide ? <CreateHotel /> : <HotelAccessDenied action="thêm" />}
    </main>
  );
}

function CreateHotel() {
  const { state, retry } = useResource("admin:lookups", getAdminLookups);
  if (state.status === "loading") return <LoadingState label="Đang tải danh mục…" />;
  if (state.status === "error") return <ErrorState error={state.error} onRetry={retry} />;
  return <CreateForm cities={state.data.destinations} />;
}

function CreateForm({ cities }: { cities: Lookup[] }) {
  const router = useRouter();
  const [form, setForm] = useState<HotelForm>(EMPTY_HOTEL_FORM);
  const { busy, fieldErrors, message, save } = useSectionSave();

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const created = await save(() => createHotel(toSaveHotelInput(form)), "Đã tạo khách sạn.");
    if (created) router.push(hotelEditHref(created.id));
  }

  return (
    <form className="adm-panel" noValidate aria-busy={busy} onSubmit={event => void onSubmit(event)}>
      <HotelInfoFields form={form} cities={cities} errorOf={key => fieldErrors[key]?.[0]}
        onChange={(key, value) => setForm(current => ({ ...current, [key]: value }))} />
      <SectionMessage message={message} />
      <div className="adm-actions">
        <button className="btn btn-primary" type="submit" disabled={busy}>
          {busy ? "Đang lưu…" : "Tạo khách sạn"}
        </button>
        <ButtonLink href={HOTEL_LIST_HREF} variant="ghost">Hủy</ButtonLink>
      </div>
    </form>
  );
}
