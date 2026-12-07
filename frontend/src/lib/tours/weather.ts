import type { WeatherIcon, WeatherMonth } from "@/types/weather";

/** Decorative only: the summary text next to it carries the meaning for screen readers. */
const ICON_EMOJI: Record<WeatherIcon, string> = {
  clear: "☀️", "partly-cloudy": "⛅", cloudy: "☁️", fog: "🌫️", drizzle: "🌦️", rain: "🌧️", snow: "❄️",
  thunderstorm: "⛈️",
};

export function weatherEmoji(icon: WeatherIcon): string {
  return ICON_EMOJI[icon];
}

export function temperatureRange(max: number | null, min: number | null): string {
  if (max === null && min === null) return "Chưa có nhiệt độ";
  if (max === null || min === null) return `${max ?? min}°C`;
  return `${min}–${max}°C`;
}

export function rainChanceLabel(chance: number | null): string {
  return chance === null ? "" : `Khả năng mưa ${chance}%`;
}

export function monthlyTitle(month: WeatherMonth): string {
  return `Thời tiết trung bình tháng ${month.month}`;
}

/** Monthly figures are past years' averages, never a forecast: say so in plain words. */
export function monthlyNote(month: WeatherMonth): string {
  return `Trung bình tháng ${month.month} các năm ${month.fromYear}–${month.toYear}, chỉ để tham khảo. `
    + "Dự báo theo ngày có khi còn khoảng 16 ngày trước ngày khởi hành.";
}

/** The forecast covers 16 days: later days of the trip are not in it yet. */
export function missingDaysNote(shown: number, tripDays: number): string | null {
  return shown < tripDays ? `Dự báo mới có ${shown}/${tripDays} ngày của chuyến đi.` : null;
}

export function tripDayCount(departureDate: string, returnDate: string): number {
  const day = 86_400_000;
  return Math.round((Date.parse(returnDate) - Date.parse(departureDate)) / day) + 1;
}
