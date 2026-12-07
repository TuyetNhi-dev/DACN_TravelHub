export type WeatherMode = "daily" | "monthly";

export type WeatherIcon =
  | "clear" | "partly-cloudy" | "cloudy" | "fog" | "drizzle" | "rain" | "snow" | "thunderstorm";

export interface WeatherDay {
  date: string;
  tempMax: number | null;
  tempMin: number | null;
  /** Highest chance of rain that day, %. */
  rainChance: number | null;
  icon: WeatherIcon;
  summary: string;
}

export interface WeatherMonth {
  month: number;
  fromYear: number;
  toYear: number;
  tempMax: number;
  tempMin: number;
  /** Share of days with at least 1 mm of rain in the sampled years, %. */
  rainyDayPercent: number;
  icon: WeatherIcon;
  summary: string;
}

export interface WeatherReport {
  place: string;
  mode: WeatherMode;
  days: WeatherDay[];
  month: WeatherMonth | null;
  sourceName: string;
  sourceUrl: string;
  licenseUrl: string;
}
