/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS build script. */
/**
 * Writes the assistant knowledge base and holiday breaks for the backend. Run after editing help-faq, policies,
 * travel-guides or the holiday calendar.
 */
const { writeFileSync } = require('node:fs');
const { buildKnowledge, serialize, OUTPUT } = require('./assistant-knowledge.cjs');
const { buildHolidays, HOLIDAYS_OUTPUT } = require('./assistant-holidays.cjs');

const knowledge = buildKnowledge();
writeFileSync(OUTPUT, serialize(knowledge));
process.stdout.write(`Wrote ${knowledge.entries.length} entries to ${OUTPUT}\n`);
const holidays = buildHolidays();
writeFileSync(HOLIDAYS_OUTPUT, serialize(holidays));
process.stdout.write(`Wrote ${holidays.breaks.length} breaks to ${HOLIDAYS_OUTPUT}\n`);
