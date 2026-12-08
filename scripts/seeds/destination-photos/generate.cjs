/*
 * Writes database/seeds/012_destination_photos.sql: library photos for published tours that still have none, chosen
 * by the tour's DESTINATION (not by tour code), so tours added later to these places get photos too when re-run.
 * Only writes the file, never connects to a database. Run from the repo root after `npm --prefix frontend install`:
 *   node scripts/seeds/destination-photos/generate.cjs
 * Deterministic: running it twice gives the same file.
 */
const fs = require('node:fs');
const path = require('node:path');

const REPO = path.resolve(__dirname, '../../..');
const OUTPUT = path.join(REPO, 'database/seeds/012_destination_photos.sql');

/**
 * locations.code → photo-library.ts / tour-place-photos.ts set. Only places the set truly shows: the "mekong" set is river life of the
 * Mekong Delta in general, so it goes to the river-tour provinces and its alt text names the region, not the city.
 */
const DESTINATION_SETS = {
  'city-can-tho': 'mekong', 'city-ben-tre': 'mekong', 'city-vinh-long': 'mekong', 'city-dong-thap': 'mekong',
  'city-an-giang': 'mekong',
  'city-ha-giang': 'hagiang', 'city-cao-bang': 'caobang', 'city-con-dao': 'condao', 'city-mui-ne': 'muine',
  'city-phu-yen': 'phuyen', 'city-quang-binh': 'quangbinh', 'city-quy-nhon': 'quynhon', 'city-tay-ninh': 'tayninh',
  'city-vung-tau': 'vungtau', 'city-ca-mau': 'camau', 'city-ly-son': 'lyson',
};
/** Label put before each photo's alt text (what the photo is honestly of). */
const SET_LABELS = {
  mekong: 'Miền Tây sông nước', hagiang: 'Hà Giang', caobang: 'Cao Bằng', condao: 'Côn Đảo', muine: 'Mũi Né',
  phuyen: 'Phú Yên', quangbinh: 'Quảng Bình', quynhon: 'Quy Nhơn', tayninh: 'Tây Ninh', vungtau: 'Vũng Tàu',
  camau: 'Cà Mau', lyson: 'Lý Sơn',
};
/**
 * Photos once filed under the wrong place (08/12/2026): rows still carrying the old wrong label are removed; a row
 * labelled with the true place (after a later re-seed) is kept.
 */
const MISLABELLED = [
  { id: '1531737212413-667205e1cda7', wrongLabel: 'Sa Pa' },
  { id: '1778809848221-effdbae7037d', wrongLabel: 'Hà Nội' },
];
/** SH-MB-017 lost its wrong Sa Pa cover: two true Sa Pa photos take the freed first slots (cover first). */
const TOUR_ADDITIONS = { code: 'SH-MB-017', set: 'sapa', pages: ['EXJPTXw48F4', '8tSX5I6__mU'], label: 'Sa Pa' };
const MAX_PHOTOS = 5;
const SORT_STEP = 10;

/** Gallery sets and the small per-place lists, as one lookup (keys never overlap). */
function loadLibrary() {
  const { loadTs } = require(path.join(REPO, 'frontend/tests/load-ts.cjs'));
  const data = file => path.join(REPO, 'frontend/src/data', file);
  const { photoLibrary } = loadTs(data('photo-library.ts'));
  const { tourPlacePhotos } = loadTs(data('tour-place-photos.ts'));
  return { ...photoLibrary, ...tourPlacePhotos };
}

const sqlText = value => `'${value.replace(/\\/g, '\\\\').replace(/'/g, "''")}'`;
const photoUrl = id => `https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=1920&q=80`;

/** One INSERT per set: the cover rotates with the tour id, so tours to the same place do not share a cover. */
function setBlock(key, photos, codes) {
  const rows = photos.map((photo, index) =>
    `  ROW(${index}, ${sqlText(photoUrl(photo.id))}, ${sqlText(`${SET_LABELS[key]}: ${photo.alt}`)})`);
  const n = photos.length;
  return [
    `-- ${key}: ${codes.join(', ')}`,
    'INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)',
    `SELECT t.id, v.image_url, v.alt_text, (MOD(v.idx + ${n} - MOD(t.id, ${n}), ${n}) + 1) * ${SORT_STEP}`,
    'FROM tours t',
    'JOIN locations l ON l.id = t.destination_id',
    'CROSS JOIN (VALUES',
    rows.join(',\n'),
    ') AS v (idx, image_url, alt_text)',
    `WHERE t.status = 'published' AND l.code IN (${codes.map(sqlText).join(', ')})`,
    '  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id);',
  ].join('\n');
}

function fixBlocks(library) {
  const removals = MISLABELLED.map(({ id, wrongLabel }) => [
    `-- Ảnh ${id} không phải ${wrongLabel}: gỡ khỏi các tour còn gắn nhãn sai.`,
    `DELETE FROM tour_images WHERE image_url LIKE ${sqlText(`%photo-${id}?%`)}`,
    `  AND alt_text LIKE ${sqlText(`${wrongLabel}:%`)};`,
  ].join('\n'));
  const { code, set, pages, label } = TOUR_ADDITIONS;
  const photos = pages.map(page => library[set]?.find(photo => photo.page === page)
    ?? (() => { throw Error(`${code}: photo ${page} not in set ${set}`); })());
  const rows = photos.map((photo, index) =>
    `  ROW(${(index + 1) * SORT_STEP}, ${sqlText(photoUrl(photo.id))}, ${sqlText(`${label}: ${photo.alt}`)})`);
  const addition = [
    `-- ${code}: ảnh Sa Pa đúng địa danh vào vị trí đầu (ảnh bìa).`,
    'INSERT INTO tour_images (tour_id, image_url, alt_text, sort_order)',
    'SELECT t.id, v.image_url, v.alt_text, v.sort_order',
    'FROM tours t',
    'CROSS JOIN (VALUES',
    rows.join(',\n'),
    ') AS v (sort_order, image_url, alt_text)',
    `WHERE t.code = ${sqlText(code)}`,
    '  AND NOT EXISTS (SELECT 1 FROM tour_images existing WHERE existing.tour_id = t.id',
    '    AND existing.image_url = v.image_url);',
  ].join('\n');
  return [...removals, addition];
}

function build(library) {
  const bySet = {};
  for (const [code, key] of Object.entries(DESTINATION_SETS)) {
    if (!library[key] || !SET_LABELS[key]) throw Error(`${code}: unknown photo set ${key}`);
    (bySet[key] ??= []).push(code);
  }
  const blocks = Object.entries(bySet)
    .map(([key, codes]) => setBlock(key, library[key].slice(0, MAX_PHOTOS), codes));
  return [
    '-- 012_destination_photos.sql',
    '-- Ảnh cho tour đang bán CHƯA có ảnh, chọn theo ĐIỂM ĐẾN. Chỉ dùng ảnh Unsplash trong thư viện đã ghi nguồn',
    '-- frontend/src/data/photo-library.ts (docs/design/image-credits.md). Bộ "mekong" là cảnh sông nước miền Tây nói',
    '-- chung nên chú thích ghi "Miền Tây sông nước", không ghi tên tỉnh. Ảnh tourPlacePhotos lấy qua Unsplash API',
    '-- (08/12/2026), từng ảnh đã mở xem. Đầu file sửa 2 ảnh từng gắn nhầm nhóm (Hang Múa, phố đèn lồng Hội An).',
    '-- Chạy lại được: tour đã có ảnh thì bỏ qua. Cần MySQL 8.0.19+ (VALUES ROW). Sinh bằng',
    '-- scripts/seeds/destination-photos/generate.cjs: sửa ở đó rồi sinh lại, không sửa tay file này.',
    'SET NAMES utf8mb4;',
    'START TRANSACTION;',
    '',
    [...fixBlocks(library), ...blocks].join('\n\n'),
    '',
    'COMMIT;',
    '',
  ].join('\n');
}

if (require.main === module) {
  fs.writeFileSync(OUTPUT, build(loadLibrary()));
  console.log(`Wrote ${path.relative(REPO, OUTPUT)}`);
}

module.exports = { build, fixBlocks, DESTINATION_SETS, SET_LABELS, MISLABELLED };
