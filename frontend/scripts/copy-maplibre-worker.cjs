/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS build script. */
/**
 * MapLibre GL 6 loads its worker from a file next to its own module (import.meta.url), which a bundled Next.js chunk
 * no longer is. Copies the worker of the installed version to public/vendor/, where BranchMap points setWorkerUrl.
 * Runs before dev and build (and after install), so the copy always matches package.json; the copy is not committed.
 */
const { copyFileSync, mkdirSync } = require('node:fs');
const { dirname, join } = require('node:path');

const source = require.resolve('maplibre-gl/dist/maplibre-gl-worker.mjs');
const target = join(__dirname, '..', 'public', 'vendor', 'maplibre-gl-worker.mjs');
mkdirSync(dirname(target), { recursive: true });
copyFileSync(source, target);
