// Types only: MapLibre itself is loaded on demand
import type { MapOptions } from 'maplibre-gl';

/**
 * MapLibre runs a web worker from its own file, which it looks for next to its
 * module: once bundled it is not there. Its code comes into the map's lazy chunk
 * as text and runs from a Blob, which needs no server MIME type for .mjs files
 * and changes with the bundle's hash, so no stale worker survives an upgrade.
 */
let workerUrl: string | undefined;
async function maplibreWorkerUrl(): Promise<string> {
  if (!workerUrl) {
    const { default: source } = await import('maplibre-gl/dist/maplibre-gl-worker.mjs', {
      with: { loader: 'text' },
    });
    workerUrl = URL.createObjectURL(new Blob([source], { type: 'text/javascript' }));
  }
  return workerUrl;
}

/** MapLibre, loaded only when a map is shown, so the other pages stay light. */
export async function loadMapLibre(): Promise<typeof import('maplibre-gl')> {
  const [maplibre, worker] = await Promise.all([import('maplibre-gl'), maplibreWorkerUrl()]);
  maplibre.setWorkerUrl(worker);
  return maplibre;
}

/**
 * How the map is moved, as in Zonedose. With a mouse or a trackpad, scrolling over it zooms, and it
 * is dragged: beside the map the page scrolls. On a phone it takes two fingers, and one goes on
 * scrolling the page, which a map as wide as the screen would otherwise trap; MapLibre says so on
 * the map.
 */
export const mapGestures = () =>
  ({
    cooperativeGestures: !globalThis.matchMedia?.('(hover: hover)').matches,
    locale: {
      'NavigationControl.ZoomIn': 'Ingrandisci',
      'NavigationControl.ZoomOut': 'Rimpicciolisci',
      'CooperativeGesturesHandler.WindowsHelpText': 'Ctrl + rotella per ingrandire la mappa',
      'CooperativeGesturesHandler.MacHelpText': '⌘ + scorrimento per ingrandire la mappa',
      'CooperativeGesturesHandler.MobileHelpText': 'Usa due dita per spostare la mappa',
    },
  }) satisfies Partial<MapOptions>;
