"use client";

import { useState, type FormEvent } from "react";
import { useFocusFirstField } from "@/hooks/useFocusFirstField";
import { useSectionSave } from "@/hooks/useSectionSave";
import {
  EMPTY_PROMOTION_FORM, promotionFormFrom, toSavePromotionInput, type PromotionForm,
} from "@/lib/admin/promotions";
import { saveAdminPromotion } from "@/services/admin-promotions";
import type { AdminPromotion } from "@/types/admin-promotion";
import { SectionMessage } from "../tours/SectionMessage";
import { PromotionFields } from "./PromotionFields";

interface PromotionEditorProps {
  /** The code being edited; absent to create one. */
  promotion?: AdminPromotion;
  onSaved: () => void;
  onClose: () => void;
}

/** Codes are paused or ended rather than deleted: orders keep the use they took. */
export function PromotionEditor({ promotion, onSaved, onClose }: PromotionEditorProps) {
  const [form, setForm] = useState<PromotionForm>(() =>
    (promotion ? promotionFormFrom(promotion) : EMPTY_PROMOTION_FORM));
  const { busy, fieldErrors, message, save } = useSectionSave();
  const formRef = useFocusFirstField<HTMLFormElement>();

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const saved = await save(() => saveAdminPromotion(toSavePromotionInput(form), promotion?.id),
      promotion ? "Đã lưu mã giảm giá." : "Đã tạo mã giảm giá.");
    if (saved) onSaved();
  }

  return (
    <form ref={formRef} className="adm-panel" noValidate aria-busy={busy} aria-labelledby="promo-editor-title"
      onSubmit={event => void submit(event)}>
      <h2 id="promo-editor-title">{promotion ? `Sửa mã ${promotion.code}` : "Thêm mã giảm giá"}</h2>
      {promotion && (
        <p className="adm-note">Đã dùng {promotion.usedCount} lượt; tổng lượt không được thấp hơn số này.</p>
      )}
      <PromotionFields form={form} errorOf={key => fieldErrors[key]?.[0]}
        onChange={patch => setForm(current => ({ ...current, ...patch }))} />
      <div className="adm-actions">
        <button type="submit" className="btn btn-primary" disabled={busy}>{busy ? "Đang lưu…" : "Lưu"}</button>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Đóng</button>
      </div>
      <SectionMessage message={message} />
    </form>
  );
}
