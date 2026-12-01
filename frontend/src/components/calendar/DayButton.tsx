"use client";

import type { KeyboardEvent } from "react";
import { formatLunar } from "@/lib/calendar/lunar";
import { rangePosition, type CalendarCell, type RangePosition } from "@/lib/calendar/month";
import { weekdayName } from "@/lib/flights/calendar";
import { formatDate } from "@/lib/format";
import type { CalendarSelection, DayInfo } from "./MonthCalendar";

/** One day of MonthCalendar: its state (selected, in range, blocked), class names and spoken label. */

export interface DayHandlers {
  selection: CalendarSelection;
  tabStop: string;
  onPick: (date: string, disabled: boolean) => void;
  onKey: (date: string, event: KeyboardEvent<HTMLButtonElement>) => void;
  onFocus: (date: string) => void;
}

interface DayState {
  /** Selection is possible in this calendar but not on this day. */
  blocked: boolean;
  selected: boolean;
  range: RangePosition;
}

function dayState(date: string, selection: CalendarSelection, info: DayInfo): DayState {
  if (selection.mode === "none") return { blocked: false, selected: false, range: null };
  if (selection.mode === "single") {
    return { blocked: info.disabled === true, selected: selection.value === date, range: null };
  }
  const range = rangePosition(date, selection.value);
  return { blocked: info.disabled === true, selected: range === "start" || range === "end", range };
}

function dayClassName(cell: CalendarCell, state: DayState, info: DayInfo): string {
  const flags: [string, boolean][] = [
    ["is-sunday", cell.isSunday],
    ["is-today", cell.isToday],
    ["is-selected", state.selected],
    ["is-in-range", state.range === "middle"],
    ["is-highlighted", info.highlighted === true],
    ["is-muted", info.muted === true],
    ["is-disabled", state.blocked],
  ];
  const holiday = cell.labelled[0];
  return ["mc-day", ...flags.filter(([, on]) => on).map(([name]) => name), holiday ? `has-${holiday.kind}` : ""]
    .filter(Boolean).join(" ");
}

function dayAriaLabel(cell: CalendarCell, state: DayState, info: DayInfo): string {
  const holidays = cell.labelled.map(item => (item.kind === "official" ? `${item.name} (nghỉ lễ)` : item.name));
  const parts = [`${weekdayName(cell.date)} ${formatDate(cell.date)}`];
  if (cell.lunar) parts.push(`âm lịch ${formatLunar(cell.lunar)}`);
  parts.push(...holidays);
  if (cell.isToday) parts.push("hôm nay");
  if (info.description) parts.push(info.description);
  if (state.blocked) parts.push("không chọn được");
  return parts.join(", ");
}

interface DayButtonProps extends DayHandlers {
  cell: CalendarCell;
  column: number;
  info: DayInfo;
}

export function DayButton({ cell, column, info, selection, tabStop, onPick, onKey, onFocus }: DayButtonProps) {
  const state = dayState(cell.date, selection, info);
  const selectable = selection.mode !== "none";
  const holiday = cell.labelled[0];
  return (
    <button type="button" className={dayClassName(cell, state, info)} data-date={cell.date} data-col={column}
      tabIndex={cell.date === tabStop ? 0 : -1} aria-label={dayAriaLabel(cell, state, info)}
      aria-pressed={selectable ? state.selected : undefined} aria-disabled={state.blocked || undefined}
      aria-current={cell.isToday ? "date" : undefined}
      onClick={() => onPick(cell.date, !selectable || state.blocked)}
      onKeyDown={event => onKey(cell.date, event)} onFocus={() => onFocus(cell.date)}>
      <span className="mc-solar">{cell.day}</span>
      <span className={cell.lunar?.day === 1 ? "mc-lunar is-first" : "mc-lunar"}>{cell.lunarLabel}</span>
      {/* Only a colour dot fits in a cell; the full name is in the tooltip, the aria-label and the page's list. */}
      {holiday && <span className={`mc-dot is-${holiday.kind}`} aria-hidden="true" />}
      {info.extra}
      {holiday && (
        <span className="mc-tip" aria-hidden="true">
          {cell.labelled.map(item => <span key={item.name} className={`is-${item.kind}`}>{item.name}</span>)}
        </span>
      )}
    </button>
  );
}
