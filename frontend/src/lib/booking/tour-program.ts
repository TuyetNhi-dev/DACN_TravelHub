import { bool, invalid, isRecord, list, num, optStr, str, type Row } from "@/lib/decode";

const RESOURCE = "chương trình tour";

export interface TourProgramDay {
  dayNumber: number;
  title: string;
  description: string | null;
}

/** Itinerary and inclusions sold with a tour order (TourProgramDto on the server). */
export interface TourProgram {
  itinerary: TourProgramDay[];
  included: string[];
  excluded: string[];
  /** Order placed before the program was saved: this is today's program, which may differ from what was sold. */
  isCurrent: boolean;
}

/** Missing or null means "not a tour" (or an older API); anything else must be a whole program. */
export function decodeTourProgram(value: unknown): TourProgram | null {
  if (value === null || value === undefined) return null;
  if (!isRecord(value)) return invalid(RESOURCE);
  const text = (row: unknown) => typeof row === "string" ? row : invalid(RESOURCE);
  return {
    itinerary: list(value.itinerary, (day: Row) => ({
      dayNumber: num(day, "dayNumber", RESOURCE), title: str(day, "title", RESOURCE),
      description: optStr(day, "description", RESOURCE),
    }), RESOURCE),
    included: Array.isArray(value.included) ? value.included.map(text) : invalid(RESOURCE),
    excluded: Array.isArray(value.excluded) ? value.excluded.map(text) : invalid(RESOURCE),
    isCurrent: bool(value, "isCurrent", RESOURCE),
  };
}

/** Shown above the program of an older order. */
export function programNote(program: TourProgram): string | null {
  return program.isCurrent
    ? "Chương trình hiện hành: đơn đặt trước khi hệ thống lưu chương trình vào đơn, nội dung có thể đã thay đổi."
    : null;
}
