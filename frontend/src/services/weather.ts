import { apiGet } from "@/lib/api-client";
import { invalid, isoDate, isRecord, itemEnvelope, list, num, optNum, str, type Row } from "@/lib/decode";
import type { WeatherDay, WeatherIcon, WeatherMonth, WeatherReport } from "@/types/weather";

const RESOURCE = "thời tiết";
const ICONS: readonly WeatherIcon[] =
  ["clear", "partly-cloudy", "cloudy", "fog", "drizzle", "rain", "snow", "thunderstorm"];

function icon(row: Row): WeatherIcon {
  const value = row.icon;
  return ICONS.find(name => name === value) ?? invalid(RESOURCE);
}

function decodeDay(row: Row): WeatherDay {
  return {
    date: isoDate(row, "date", RESOURCE), tempMax: optNum(row, "tempMax", RESOURCE),
    tempMin: optNum(row, "tempMin", RESOURCE), rainChance: optNum(row, "rainChance", RESOURCE),
    icon: icon(row), summary: str(row, "summary", RESOURCE),
  };
}

function decodeMonth(row: Row): WeatherMonth {
  return {
    month: num(row, "month", RESOURCE), fromYear: num(row, "fromYear", RESOURCE),
    toYear: num(row, "toYear", RESOURCE), tempMax: num(row, "tempMax", RESOURCE),
    tempMin: num(row, "tempMin", RESOURCE), rainyDayPercent: num(row, "rainyDayPercent", RESOURCE),
    icon: icon(row), summary: str(row, "summary", RESOURCE),
  };
}

function decodeReport(row: Row): WeatherReport {
  const mode = row.mode === "daily" || row.mode === "monthly" ? row.mode : invalid(RESOURCE);
  return {
    place: str(row, "place", RESOURCE), mode, days: list(row.days, decodeDay, RESOURCE),
    month: isRecord(row.month) ? decodeMonth(row.month) : null,
    sourceName: str(row, "sourceName", RESOURCE), sourceUrl: str(row, "sourceUrl", RESOURCE),
    licenseUrl: str(row, "licenseUrl", RESOURCE),
  };
}

/** Null (HTTP 204) when there is nothing to show: no coordinates, past dates or the weather service is down. */
export async function getTourWeather(tourId: string, from: string, to: string,
  signal?: AbortSignal): Promise<WeatherReport | null> {
  const query = new URLSearchParams({ from, to });
  const value = await apiGet(`/api/tours/${encodeURIComponent(tourId)}/weather?${query}`, signal);
  return value === null ? null : itemEnvelope(value, decodeReport, RESOURCE);
}
