"use client";

import { Skeleton } from "@/components/ui/Skeleton";
import { useTourWeather } from "@/hooks/useTourWeather";
import { formatDate } from "@/lib/format";
import {
  missingDaysNote, monthlyNote, monthlyTitle, rainChanceLabel, temperatureRange, tripDayCount, weatherEmoji,
} from "@/lib/tours/weather";
import type { TourDeparture } from "@/types/tour";
import type { WeatherDay, WeatherMonth, WeatherReport } from "@/types/weather";

interface TourWeatherProps {
  tourId: string;
  departure: TourDeparture | null;
}

/** Weather at the destination for the chosen departure. Errors and "nothing to show" hide the box. */
export function TourWeather({ tourId, departure }: TourWeatherProps) {
  const { state } = useTourWeather(tourId, departure?.departureDate ?? null, departure?.returnDate ?? null);
  if (!departure || state.status === "error" || (state.status === "ready" && state.data === null)) return null;
  return (
    <section className="tour-weather" aria-busy={state.status === "loading"}>
      {state.status === "loading" ? (
        <>
          <h2>Thời tiết tại điểm đến</h2>
          <Skeleton className="tour-weather-skeleton" />
          <span className="sr-only">Đang tải thời tiết…</span>
        </>
      ) : state.data && <WeatherBody report={state.data} departure={departure} />}
    </section>
  );
}

function WeatherBody({ report, departure }: { report: WeatherReport; departure: TourDeparture }) {
  const tripDays = tripDayCount(departure.departureDate, departure.returnDate);
  return (
    <>
      <h2>{report.month ? monthlyTitle(report.month) : "Dự báo thời tiết"} tại {report.place}</h2>
      {report.month ? <MonthCard month={report.month} /> : (
        <>
          <ul className="tour-weather-days">
            {report.days.map(day => <DayCard key={day.date} day={day} />)}
          </ul>
          {missingDaysNote(report.days.length, tripDays) && (
            <p className="tour-weather-note">{missingDaysNote(report.days.length, tripDays)}</p>
          )}
        </>
      )}
      <p className="tour-weather-source">
        Dữ liệu thời tiết: <a href={report.sourceUrl} target="_blank" rel="noopener noreferrer">
          {report.sourceName}</a> (<a href={report.licenseUrl} target="_blank" rel="noopener noreferrer">
          CC BY 4.0</a>), đã làm tròn{report.month ? " và tính trung bình" : ""}.
      </p>
    </>
  );
}

function DayCard({ day }: { day: WeatherDay }) {
  return (
    <li>
      <small>{formatDate(day.date)}</small>
      <span className="tour-weather-emoji" aria-hidden="true">{weatherEmoji(day.icon)}</span>
      <b>{temperatureRange(day.tempMax, day.tempMin)}</b>
      <small>{day.summary}</small>
      {day.rainChance !== null && <small>{rainChanceLabel(day.rainChance)}</small>}
    </li>
  );
}

function MonthCard({ month }: { month: WeatherMonth }) {
  return (
    <div className="tour-weather-month">
      <span className="tour-weather-emoji" aria-hidden="true">{weatherEmoji(month.icon)}</span>
      <div>
        <b>{temperatureRange(month.tempMax, month.tempMin)} · {month.summary}</b>
        <small>Khoảng {month.rainyDayPercent}% số ngày có mưa</small>
        <p className="tour-weather-note">{monthlyNote(month)}</p>
      </div>
    </div>
  );
}
