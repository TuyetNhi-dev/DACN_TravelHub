/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS build script. */
/**
 * Holiday breaks for the assistant's holiday_breaks tool, computed by the same lib as /ky-nghi so both always agree.
 * holidayBreaks() depends on "today", so it runs from 1 January of each listed year and the results are merged;
 * the backend drops breaks that ended and bridge days already past. Used by export-assistant-knowledge.cjs and by
 * tests/assistant-knowledge.test.cjs.
 */
const path = require('node:path');
const { loadTs } = require('../tests/load-ts.cjs');

const root = path.join(__dirname, '..');
const HOLIDAYS_OUTPUT = path.join(root, '..', 'backend', 'src', 'TravelHub.Api', 'Features', 'Assistant',
  'assistant-holidays.json');
/** shortcut: fixed span of years, extend LAST_YEAR (and re-export) before 2031. */
const FIRST_YEAR = 2026;
const LAST_YEAR = 2031;

function loadBreaks() {
  const at = file => path.join(root, file);
  const lunar = loadTs(at('src/lib/calendar/lunar.ts'));
  const holidays = loadTs(at('src/lib/calendar/vn-holidays.ts'), { '@/lib/calendar/lunar': lunar });
  const calendar = loadTs(at('src/lib/flights/calendar.ts'));
  return loadTs(at('src/lib/calendar/holiday-breaks.ts'), {
    '@/lib/flights/calendar': calendar, '@/lib/calendar/vn-holidays': holidays,
  });
}

function buildHolidays() {
  const lib = loadBreaks();
  const byId = new Map();
  for (let year = FIRST_YEAR; year <= LAST_YEAR; year++) {
    for (const item of lib.holidayBreaks(`${year}-01-01`)) if (!byId.has(item.id)) byId.set(item.id, item);
  }
  const breaks = [...byId.values()].sort((a, b) => a.start.localeCompare(b.start)).map(item => ({
    start: item.start, end: item.end, days: item.days, holidayNames: item.holidayNames,
    scheduleNote: item.scheduleNote, bridge: item.bridge,
  }));
  return JSON.parse(JSON.stringify({ source: 'frontend/src/lib/calendar/holiday-breaks.ts', breaks }));
}

module.exports = { buildHolidays, HOLIDAYS_OUTPUT };
