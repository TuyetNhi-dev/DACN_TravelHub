"use client";

import { useState, type FormEvent } from "react";
import { ApiError } from "@/lib/api-client";
import { vietnamToday } from "@/lib/format";
import { searchDuffelSandbox } from "@/services/flight-sandbox";
import type { DuffelSandboxOffer, DuffelSandboxSearchResult } from "@/types/flight-sandbox";
import type { CabinClass } from "@/types/flight";

const CABINS: { value: CabinClass; label: string }[] = [
  { value: "economy", label: "Phổ thông" },
  { value: "premium_economy", label: "Phổ thông đặc biệt" },
  { value: "business", label: "Thương gia" },
  { value: "first", label: "Hạng nhất" },
];

type SandboxSearchInput = Parameters<typeof searchDuffelSandbox>[0];

export function FlightSandboxSearch() {
  const [result, setResult] = useState<DuffelSandboxSearchResult | null>(null);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  async function search(input: SandboxSearchInput) {
    setLoading(true);
    setError("");
    setResult(null);
    try {
      setResult(await searchDuffelSandbox(input));
    } catch (cause) {
      setError(cause instanceof ApiError ? cause.message : "Không thể tìm chuyến bay thử nghiệm.");
    } finally {
      setLoading(false);
    }
  }

  return (
    <>
      <SandboxSearchForm loading={loading} onSearch={search} />
      {loading && <p role="status">Đang gửi yêu cầu tới Duffel test mode…</p>}
      {error && <p role="alert" className="sf-error">{error}</p>}
      {result && <SandboxResults result={result} />}
    </>
  );
}

function SandboxSearchForm({ loading, onSearch }: {
  loading: boolean;
  onSearch: (input: SandboxSearchInput) => void;
}) {
  const [search, setSearch] = useState<SandboxSearchInput>({
    from: "JFK", to: "EWR", date: vietnamToday(), cabin: "economy", passengers: 1,
  });
  function updateSearch(partial: Partial<SandboxSearchInput>) {
    setSearch(current => ({ ...current, ...partial }));
  }
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    onSearch({ ...search, returnDate: search.returnDate || undefined });
  }

  return (
    <form className="sf-panel fsb-form" role="search" onSubmit={submit} aria-label="Tìm chuyến bay sandbox">
      <SandboxRouteFields search={search} onChange={updateSearch} />
      <SandboxOptionsFields search={search} onChange={updateSearch} />
      <button className="btn btn-primary" disabled={loading} type="submit">
        {loading ? "Đang tìm…" : "Tìm chuyến thử nghiệm"}
      </button>
    </form>
  );
}

function SandboxRouteFields({ search, onChange }: SearchFieldsProps) {
  return (
    <>
      <label>Mã sân bay đi<input required maxLength={3} pattern="[A-Za-z]{3}" value={search.from}
        onChange={event => onChange({ from: event.target.value.toUpperCase() })} /></label>
      <label>Mã sân bay đến<input required maxLength={3} pattern="[A-Za-z]{3}" value={search.to}
        onChange={event => onChange({ to: event.target.value.toUpperCase() })} /></label>
      <label>Ngày đi<input required type="date" min={vietnamToday()} value={search.date}
        onChange={event => onChange({ date: event.target.value })} /></label>
      <label>Ngày về (không bắt buộc)<input type="date" min={search.date} value={search.returnDate ?? ""}
        onChange={event => onChange({ returnDate: event.target.value || undefined })} /></label>
    </>
  );
}

function SandboxOptionsFields({ search, onChange }: SearchFieldsProps) {
  return (
    <>
      <label>Hành khách<select value={search.passengers}
        onChange={event => onChange({ passengers: Number(event.target.value) })}>
        {[1, 2, 3, 4, 5, 6, 7, 8, 9].map(count =>
          <option key={count} value={count}>{count} người lớn</option>)}
      </select></label>
      <label>Hạng vé<select value={search.cabin}
        onChange={event => onChange({ cabin: event.target.value as CabinClass })}>
        {CABINS.map(item => <option key={item.value} value={item.value}>{item.label}</option>)}
      </select></label>
    </>
  );
}

interface SearchFieldsProps {
  search: SandboxSearchInput;
  onChange: (partial: Partial<SandboxSearchInput>) => void;
}

function SandboxResults({ result }: { result: DuffelSandboxSearchResult }) {
  return (
    <section className="fsb-results" aria-live="polite">
      <div className="sf-error"><strong>Chế độ thử nghiệm.</strong> {result.notice}</div>
      <h2>Kết quả: {result.offers.length} lựa chọn</h2>
      {result.offers.length === 0 ? <p>Sandbox không trả chuyến bay cho hành trình này.</p> :
        result.offers.map(offer => <SandboxOffer key={offer.offerId} offer={offer} />)}
    </section>
  );
}

function SandboxOffer({ offer }: { offer: DuffelSandboxOffer }) {
  return (
    <article className="sf-panel fsb-offer">
      <div className="fsb-price"><strong>{formatAmount(offer.totalAmount, offer.currency)}</strong>
        <small>Tổng giá sandbox · {offer.airline}</small></div>
      {offer.slices.map((slice, index) => (
        <div className="fsb-slice" key={`${offer.offerId}-${index}`}>
          <h3>{index === 0 ? "Chiều đi" : "Chiều về"}: {slice.originCode} → {slice.destinationCode}</h3>
          {slice.segments.map((segment, segmentIndex) => (
            <p key={`${segment.flightNumber}-${segmentIndex}`}>
              <strong>{segment.airline} · {segment.flightNumber}</strong><br />
              {segment.originName} ({segment.originCode}) · giờ địa phương: {segment.departingAt}<br />
              {segment.destinationName} ({segment.destinationCode}) · giờ địa phương: {segment.arrivingAt}
            </p>
          ))}
        </div>
      ))}
    </article>
  );
}

function formatAmount(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat("vi-VN", { style: "currency", currency }).format(amount);
  } catch {
    return `${amount} ${currency}`;
  }
}
