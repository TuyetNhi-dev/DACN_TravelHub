import type { StyleSpecification } from "@maplibre/maplibre-gl-style-spec";
import { ApiError } from "@/lib/api-client";
import { MAP_STYLE_URLS, prepareStyle, TILEJSON_URL, type MapTheme, type TileJson } from "@/lib/branch-map";

const LOAD_ERROR = "Chưa tải được bản đồ. Vui lòng thử lại.";

/** OpenFreeMap's public style and tile description (no key, no cookies), checked before use. */
async function getJson(url: string, signal: AbortSignal): Promise<unknown> {
  const response = await fetch(url, { signal });
  if (!response.ok) throw new ApiError(LOAD_ERROR);
  return response.json();
}

function isStyle(value: unknown): value is StyleSpecification {
  const style = value as Partial<StyleSpecification> | null;
  return !!style && Array.isArray(style.layers) && typeof style.sources === "object" && style.sources !== null;
}

function isTileJson(value: unknown): value is TileJson {
  const tiles = (value as Partial<TileJson> | null)?.tiles;
  return Array.isArray(tiles) && tiles.length > 0 && tiles.every(url => typeof url === "string");
}

/** The office map style for a theme, with Vietnamese labels and the East Sea rule applied. */
export async function getBranchMapStyle(theme: MapTheme, signal: AbortSignal): Promise<StyleSpecification> {
  const [style, tileJson] = await Promise.all([getJson(MAP_STYLE_URLS[theme], signal), getJson(TILEJSON_URL, signal)]);
  if (!isStyle(style) || !isTileJson(tileJson)) throw new ApiError(LOAD_ERROR);
  return prepareStyle(style, tileJson);
}
