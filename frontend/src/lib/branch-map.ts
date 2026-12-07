/**
 * The office map's style, built from an OpenFreeMap style (OpenMapTiles schema). Pure, so it is unit tested:
 * - every name label reads name:vi, else the default name;
 * - no tile label is drawn inside the East Sea area (foreign names of the archipelagos and the sea); SàiHành's own
 *   labels "Quần đảo Hoàng Sa (Việt Nam)", "Quần đảo Trường Sa (Việt Nam)" and "Biển Đông" are drawn instead;
 * - the vector source carries the attribution the map shows (OpenFreeMap terms: OpenMapTiles + OpenStreetMap).
 */
import type {
  ExpressionSpecification, FilterSpecification, GeoJSONSourceSpecification, LayerSpecification,
  StyleSpecification, SymbolLayerSpecification, VectorSourceSpecification,
} from "@maplibre/maplibre-gl-style-spec";

export type MapTheme = "light" | "dark";

export const MAP_STYLE_URLS: Record<MapTheme, string> = {
  light: "https://tiles.openfreemap.org/styles/liberty",
  dark: "https://tiles.openfreemap.org/styles/dark",
};
export const TILEJSON_URL = "https://tiles.openfreemap.org/planet";
const TILE_SOURCE = "openmaptiles";
const LINK = 'target="_blank" rel="noopener noreferrer"';
export const MAP_ATTRIBUTION = `<a href="https://openfreemap.org" ${LINK}>OpenFreeMap</a> `
  + `<a href="https://www.openmaptiles.org/" ${LINK}>© OpenMapTiles</a> `
  + `<a href="https://www.openstreetmap.org/copyright" ${LINK}>© OpenStreetMap contributors</a>`;

type LngLat = [number, number];
/** The whole country with both archipelagos: the opening view. [west, south], [east, north]. */
export const VIETNAM_BOUNDS: [LngLat, LngLat] = [[102.1, 7.2], [117.9, 23.5]];
/** Panning stops around Vietnam and the East Sea. */
export const MAX_BOUNDS: [LngLat, LngLat] = [[97.0, 2.5], [124.0, 26.0]];
export const BRANCH_ZOOM = 15;
export const SINGLE_BRANCH_ZOOM = 13;

/**
 * The East Sea from the Paracels to the Spratlys, off the Vietnamese coast (Lý Sơn, Phú Quý stay outside) and short
 * of Hainan, Palawan and Luzon. Tile labels (points, lines) inside it are hidden.
 */
export const EAST_SEA_AREA = {
  type: "Polygon" as const,
  coordinates: [[
    [109.4, 5.0], [117.2, 5.0], [117.2, 12.5], [119.2, 15.0], [119.2, 19.5], [113.0, 19.5], [111.6, 18.0],
    [110.2, 17.2], [109.4, 15.0], [109.4, 5.0],
  ]],
};

export const VIETNAMESE_SEA_LABELS = [
  { name: "Quần đảo Hoàng Sa (Việt Nam)", kind: "archipelago", coordinates: [112.0, 16.5] },
  { name: "Quần đảo Trường Sa (Việt Nam)", kind: "archipelago", coordinates: [114.3, 10.0] },
  { name: "Biển Đông", kind: "sea", coordinates: [113.2, 13.3] },
] as const;

const LOCAL_NAME: ExpressionSpecification = ["coalesce", ["get", "name:vi"], ["get", "name"]];
const OUTSIDE_EAST_SEA: FilterSpecification = ["!", ["within", EAST_SEA_AREA]];
const LABEL_SOURCE = "vn-sea-labels";

/** True for a text field built from a name (not a road number: ["get", "ref"]). */
export function usesName(field: unknown): boolean {
  return /"name(?:[:_][^"]*)?"/.test(JSON.stringify(field ?? null));
}

export function outsideEastSea(filter: FilterSpecification | undefined): FilterSpecification {
  return filter ? ["all", OUTSIDE_EAST_SEA, filter] as FilterSpecification : OUTSIDE_EAST_SEA;
}

function localizeLayer(layer: LayerSpecification): LayerSpecification {
  if (layer.type !== "symbol" || !layer.layout?.["text-field"]) return layer;
  const layout = usesName(layer.layout["text-field"]) ? { ...layer.layout, "text-field": LOCAL_NAME } : layer.layout;
  return { ...layer, layout, filter: outsideEastSea(layer.filter) };
}

/** The look of an existing label of the style, so SàiHành's labels match it in both themes. */
function labelLookLike(layers: LayerSpecification[], sourceLayer: string): Partial<SymbolLayerSpecification> {
  const model = layers.find((layer): layer is SymbolLayerSpecification =>
    layer.type === "symbol" && layer["source-layer"] === sourceLayer && usesName(layer.layout?.["text-field"]));
  return { paint: model?.paint, layout: { "text-font": model?.layout?.["text-font"] ?? ["Noto Sans Regular"] } };
}

function seaLabelLayers(layers: LayerSpecification[]): SymbolLayerSpecification[] {
  const kinds = [
    ["archipelago", labelLookLike(layers, "place")], ["sea", labelLookLike(layers, "water_name")],
  ] as const;
  return kinds.map(([kind, look]) => ({
    id: `${LABEL_SOURCE}-${kind}`, type: "symbol", source: LABEL_SOURCE,
    filter: ["==", ["get", "kind"], kind],
    layout: { ...look.layout, "text-field": ["get", "name"], "text-size": kind === "sea" ? 16 : 13,
      "text-max-width": 9, "text-allow-overlap": true },
    paint: look.paint,
  }));
}

function seaLabelSource(): GeoJSONSourceSpecification {
  return {
    type: "geojson",
    data: {
      type: "FeatureCollection",
      features: VIETNAMESE_SEA_LABELS.map(label => ({
        type: "Feature", properties: { name: label.name, kind: label.kind },
        geometry: { type: "Point", coordinates: [...label.coordinates] },
      })),
    },
  };
}

export interface TileJson {
  tiles: string[];
  minzoom?: number;
  maxzoom?: number;
}

/** The downloaded style with Vietnamese labels, the East Sea rule and the map's attribution. */
export function prepareStyle(style: StyleSpecification, tileJson: TileJson): StyleSpecification {
  const vector: VectorSourceSpecification = {
    type: "vector", tiles: tileJson.tiles, attribution: MAP_ATTRIBUTION,
    ...(tileJson.minzoom === undefined ? {} : { minzoom: tileJson.minzoom }),
    ...(tileJson.maxzoom === undefined ? {} : { maxzoom: tileJson.maxzoom }),
  };
  const layers = style.layers.map(localizeLayer);
  return {
    ...style,
    sources: { ...style.sources, [TILE_SOURCE]: vector, [LABEL_SOURCE]: seaLabelSource() },
    layers: [...layers, ...seaLabelLayers(style.layers)],
  };
}
