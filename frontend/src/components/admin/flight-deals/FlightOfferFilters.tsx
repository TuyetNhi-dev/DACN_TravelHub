"use client";

import { FLIGHT_OFFER_KINDS } from "@/lib/admin/flight-deals";
import { CABIN_CLASSES } from "@/lib/flights/search";
import type { FlightOfferFilter } from "@/services/admin-flight-deals";
import type { Lookup } from "@/types/admin";
import type { FlightOfferKind } from "@/types/admin-flight";
import type { CabinClass } from "@/types/flight";

interface FlightOfferFiltersProps {
  filter: FlightOfferFilter;
  airports: Lookup[];
  onChange: (patch: Partial<FlightOfferFilter>) => void;
}

/** Every change reloads at once; the server filters and pages, never this screen. */
export function FlightOfferFilters({ filter, airports, onChange }: FlightOfferFiltersProps) {
  const airportSelect = (key: "originId" | "destinationId", label: string) => (
    <label className="sh-field">{label}<select name={key} value={filter[key]}
      onChange={event => onChange({ [key]: event.target.value })}>
      <option value="">Tất cả</option>
      {airports.map(airport => <option key={airport.id} value={airport.id}>{airport.name}</option>)}
    </select></label>
  );
  return (
    <div className="sh-toolbar" role="group" aria-label="Lọc vé máy bay">
      {airportSelect("originId", "Điểm đi")}
      {airportSelect("destinationId", "Điểm đến")}
      <label className="sh-field">Bay từ ngày
        <input name="departFrom" type="date" value={filter.departFrom}
          onChange={event => onChange({ departFrom: event.target.value })} />
      </label>
      <label className="sh-field">Đến ngày
        <input name="departTo" type="date" value={filter.departTo} min={filter.departFrom || undefined}
          onChange={event => onChange({ departTo: event.target.value })} />
      </label>
      <label className="sh-field">Hạng ghế<select name="cabin" value={filter.cabin}
        onChange={event => onChange({ cabin: event.target.value as CabinClass | "" })}>
        <option value="">Tất cả</option>
        {CABIN_CLASSES.map(cabin => <option key={cabin.value} value={cabin.value}>{cabin.label}</option>)}
      </select></label>
      <label className="sh-field">Loại<select name="kind" value={filter.kind}
        onChange={event => onChange({ kind: event.target.value as FlightOfferKind })}>
        {FLIGHT_OFFER_KINDS.map(kind => <option key={kind.value} value={kind.value}>{kind.label}</option>)}
      </select></label>
    </div>
  );
}
