"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { Icon, type IconName } from "@/components/ui/Icon";
import { addDays, stayParams } from "@/lib/hotels/stay";
import { airportCode, flightSearchParams } from "@/lib/flights/search";
import { vietnamToday } from "@/lib/format";
import {
  BUDGET_PAGE, budgetError, budgetParams, INITIAL_BUDGET_FORM, type BudgetForm,
} from "@/lib/tours/budget";
import { BudgetSearchFields, BudgetSearchHint } from "./BudgetSearchFields";
import { SearchField } from "./SearchField";

type Tab = "tour" | "hotel" | "flight" | "budget";
type PlaceTab = Exclude<Tab, "budget">;

const TABS: { id: Tab; label: string; icon: IconName }[] = [
  { id: "tour", label: "Tour du lịch", icon: "ticket" },
  { id: "hotel", label: "Khách sạn", icon: "hotel" },
  { id: "flight", label: "Vé máy bay", icon: "plane" },
  { id: "budget", label: "Theo ngân sách", icon: "wallet" },
];

const HINTS: Record<PlaceTab, string> = {
  tour: "Tour trọn gói, chỗ được giữ khi bạn thanh toán.",
  hotel: "Giá phòng là giá hợp đồng với đối tác, chờ xác nhận còn phòng khi đặt.",
  flight: "Giá vé là giá hợp đồng với đối tác, chờ xác nhận còn chỗ khi đặt.",
};

interface PlaceSearch {
  destination: string;
  origin: string;
  date: string;
}

/** Hands the search to the matching listing page, where filtering happens against the API. */
export function HomeSearch() {
  const router = useRouter();
  const [tab, setTab] = useState<Tab>("tour");
  const [place, setPlace] = useState<PlaceSearch>({ destination: "", origin: "SGN", date: "" });
  const [budget, setBudget] = useState<BudgetForm>(INITIAL_BUDGET_FORM);
  const blocked = tab === "budget" && budgetError(budget.budget) !== null;

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (blocked) return;
    router.push(tab === "budget" ? `${BUDGET_PAGE}?${budgetParams(budget)}` : placeUrl(tab, place));
  }

  return (
    <div className="search-box">
      <SearchTabs tab={tab} onChange={setTab} />
      <form className="search-fields" role="search" aria-label="Tìm dịch vụ du lịch" onSubmit={search}>
        {tab === "budget"
          ? <BudgetSearchFields form={budget} onChange={setBudget} />
          : <PlaceFields tab={tab} value={place} onChange={setPlace} />}
        <button className="search-submit" type="submit" disabled={blocked}>
          <Icon name="search" /><span>{tab === "budget" ? "Gợi ý tour" : "Tìm kiếm"}</span>
        </button>
      </form>
      {tab === "budget"
        ? <BudgetSearchHint form={budget} onChange={setBudget} />
        : <p className="search-message">{HINTS[tab]}</p>}
    </div>
  );
}

function SearchTabs({ tab, onChange }: { tab: Tab; onChange: (tab: Tab) => void }) {
  return (
    <div className="search-tabs" role="group" aria-label="Loại dịch vụ">
      {TABS.map(item => (
        <button key={item.id} type="button" aria-pressed={tab === item.id}
          className={tab === item.id ? "selected" : ""} onClick={() => onChange(item.id)}>
          <Icon name={item.icon} size={18} />{item.label}
        </button>
      ))}
    </div>
  );
}

const DATE_LABELS: Record<PlaceTab, string> = { tour: "Ngày khởi hành", hotel: "Ngày nhận phòng", flight: "Ngày bay" };

interface PlaceFieldsProps {
  tab: PlaceTab;
  value: PlaceSearch;
  onChange: (value: PlaceSearch) => void;
}

function PlaceFields({ tab, value, onChange }: PlaceFieldsProps) {
  const set = (patch: Partial<PlaceSearch>) => onChange({ ...value, ...patch });
  return (
    <>
      {tab === "flight" && (
        <SearchField icon="plane" label="Điểm đi">
          <input name="origin" value={value.origin} onChange={event => set({ origin: event.target.value })}
            placeholder="Thành phố hoặc mã sân bay" maxLength={100} />
        </SearchField>
      )}
      <SearchField icon="map" label={tab === "hotel" ? "Khách sạn hoặc thành phố" : "Bạn muốn đi đâu?"}>
        <input name="destination" value={value.destination}
          onChange={event => set({ destination: event.target.value })}
          placeholder={tab === "flight" ? "Ví dụ: Hà Nội hoặc HAN" : "Tên điểm đến…"} maxLength={200} />
      </SearchField>
      <SearchField icon="calendar" label={DATE_LABELS[tab]}>
        <input name="date" type="date" min={vietnamToday()} value={value.date}
          onChange={event => set({ date: event.target.value })} />
      </SearchField>
    </>
  );
}

function placeUrl(tab: PlaceTab, { destination: rawDestination, origin, date }: PlaceSearch): string {
  const destination = rawDestination.trim();
  if (tab === "tour") {
    const params = new URLSearchParams();
    if (destination) params.set("q", destination);
    if (date) params.set("date", date);
    return "/tour?" + params;
  }
  if (tab === "hotel") {
    const checkIn = date || addDays(vietnamToday(), 1);
    const params = stayParams({ checkIn, checkOut: addDays(checkIn, 1), guests: 2, rooms: 1 });
    if (destination) params.set("q", destination);
    return "/khach-san?" + params;
  }
  return "/ve-may-bay?" + flightSearchParams({
    from: airportCode(origin) || origin, to: airportCode(destination) || destination,
    date: date || vietnamToday(), passengers: 1, cabin: "economy",
  });
}
