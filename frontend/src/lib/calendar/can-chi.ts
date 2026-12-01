/** Can chi (heavenly stems and earthly branches) of a lunar year. */

export const HEAVENLY_STEMS = ['Giáp', 'Ất', 'Bính', 'Đinh', 'Mậu', 'Kỷ', 'Canh', 'Tân', 'Nhâm', 'Quý'] as const;
export const EARTHLY_BRANCHES = [
  'Tý', 'Sửu', 'Dần', 'Mão', 'Thìn', 'Tỵ', 'Ngọ', 'Mùi', 'Thân', 'Dậu', 'Tuất', 'Hợi',
] as const;

const mod = (n: number, m: number) => ((n % m) + m) % m;

/** Can chi of a lunar year, e.g. 2025 → "Ất Tỵ". Pass the lunar year (dates before Tết belong to the previous one). */
export function yearCanChi(lunarYear: number): string {
  return `${HEAVENLY_STEMS[mod(lunarYear + 6, 10)]} ${EARTHLY_BRANCHES[mod(lunarYear + 8, 12)]}`;
}
