import { Component, ElementRef, OnDestroy, afterNextRender, effect, inject, input, output, viewChild } from '@angular/core';
import L from 'leaflet';
import { I18n } from '../core/i18n/i18n';
import { Point } from '../core/models';

/** The visible map area – plain numbers, so the page does not depend on Leaflet. */
export interface MapBounds {
  south: number;
  west: number;
  north: number;
  east: number;
}

/**
 * Leaflet map with clustered markers.
 * Angular concepts used here:
 * - `input()` / `output()`: the component's bindings – the parent writes `[points]="…"` and `(selected)="…"`.
 * - `afterNextRender`: runs once the element exists in the browser – Leaflet needs a real <div> to draw into.
 * - `effect`: re-runs whenever a signal it reads changes – here: new points → new markers.
 */
@Component({
  selector: 'app-points-map',
  template: `<div #map class="rounded border map" role="region" [attr.aria-label]="t('map.label')"></div>`,
  styles: `
    .map { height: 440px; }
    @media (max-width: 575.98px) { .map { height: 320px; } }
  `,
})
export class PointsMap implements OnDestroy {
  private readonly i18n = inject(I18n);
  protected readonly t = this.i18n.t;
  readonly points = input.required<Point[]>();
  /** Fired by the "Wybierz" button in a popup. */
  readonly selected = output<Point>();
  /** Fired when a popup opens – the page highlights the list row. */
  readonly focused = output<string>();
  /**
   * Fired after the *user* moved the map (drag, wheel, zoom buttons, keys) – the page filters its list to this area.
   * Moves made by code (fit to a new city, zoom to a list row, popup auto-pan) are not reported,
   * so clicking a row does not shrink the list the user is reading.
   */
  readonly viewChanged = output<MapBounds>();
  /** Time of the user's last input on the map (not on a point / popup); -Infinity = none (0 would count as "recent" right after page load). */
  private lastUserInput = Number.NEGATIVE_INFINITY;
  private destroyed = false;

  private readonly element = viewChild.required<ElementRef<HTMLDivElement>>('map');
  private map?: L.Map;
  private cluster?: L.MarkerClusterGroup;
  private zoom?: L.Control.Zoom;
  private readonly markers = new Map<string, L.Marker>();

  constructor() {
    afterNextRender(async () => {
      // leaflet.markercluster extends the global `L` – give it the same object we use, then load it
      (globalThis as unknown as { L: typeof L }).L = L;
      await import('leaflet.markercluster');
      if (this.destroyed) return; // the page was left while the plugin loaded
      this.map = L.map(this.element().nativeElement, { zoomControl: false });
      this.translateMap();
      L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
      }).addTo(this.map);
      this.cluster = L.markerClusterGroup({ showCoverageOnHover: false });
      this.map.addLayer(this.cluster);
      // user input on the map → the next finished move ('moveend', once per pan/zoom) is reported
      const container = this.element().nativeElement;
      for (const type of ['pointerdown', 'wheel', 'keydown', 'touchstart']) {
        container.addEventListener(type, (e) => {
          const target = e.target as HTMLElement;
          // a click / Enter on a point or in its popup opens the popup – the auto-pan that follows is not the user's move
          // (cluster bubbles are markers too, but clicking one is the user zooming in)
          const onPoint = target.closest('.leaflet-popup') || (target.closest('.leaflet-marker-icon') && !target.closest('.marker-cluster'));
          this.lastUserInput = onPoint ? Number.NEGATIVE_INFINITY : performance.now();
        }, { passive: true });
      }
      // a move that *starts* right after user input is the user's (drag, wheel, +/- buttons, arrow keys)
      let userMove = false;
      this.map.on('movestart', () => (userMove = performance.now() - this.lastUserInput < 600));
      this.map.on('moveend', () => {
        if (!userMove) return;
        userMove = false;
        const b = this.map!.getBounds();
        this.viewChanged.emit({ south: b.getSouth(), west: b.getWest(), north: b.getNorth(), east: b.getEast() });
      });
      this.draw(this.points());
    });
    effect(() => this.draw(this.points()));
    effect(() => this.translateMap());
  }

  /** List → map: zoom to the point (opening its cluster) and open its popup. */
  focus(code: string): void {
    const marker = this.markers.get(code);
    if (!marker || !this.map || !this.cluster) {
      return;
    }
    this.lastUserInput = Number.NEGATIVE_INFINITY; // the zoom below is ours, not the user's
    this.element().nativeElement.scrollIntoView({ behavior: 'smooth', block: 'center' });
    this.cluster.zoomToShowLayer(marker, () => {
      this.map!.setView(marker.getLatLng(), Math.max(this.map!.getZoom(), 16));
      marker.openPopup();
    });
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    this.map?.remove();
  }

  /** Leaflet's own texts: new zoom buttons in the current language; an open popup is closed (the next one is translated). */
  private translateMap(): void {
    const zoomInTitle = this.t('map.zoomIn');
    const zoomOutTitle = this.t('map.zoomOut');
    if (!this.map) return; // not rendered yet
    this.zoom?.remove();
    this.zoom = L.control.zoom({ zoomInTitle, zoomOutTitle }).addTo(this.map);
    this.map.closePopup();
  }

  private draw(points: Point[]): void {
    if (!this.map || !this.cluster) {
      return; // not rendered yet – afterNextRender draws
    }
    this.cluster.clearLayers();
    this.markers.clear();
    const bounds: L.LatLngTuple[] = [];
    for (const p of points) {
      if (p.latitude == null || p.longitude == null) {
        continue; // no coordinates: list only
      }
      const icon = L.divIcon({
        className: 'point-marker point-ppp',
        iconSize: [18, 18],
        iconAnchor: [9, 9],
        popupAnchor: [0, -9],
      });
      const marker = L.marker([p.latitude, p.longitude], { icon, title: `${p.pointCode} ${p.streetName ?? ''}`, keyboard: true });
      marker.bindPopup(() => this.popup(p));
      marker.on('popupopen', () => this.focused.emit(p.pointCode));
      this.cluster.addLayer(marker);
      this.markers.set(p.pointCode, marker);
      bounds.push([p.latitude, p.longitude]);
    }
    if (bounds.length) {
      this.map.fitBounds(bounds, { padding: [24, 24], maxZoom: 15 });
    } else {
      this.map.setView([52.07, 19.48], 6); // Poland
    }
  }

  /** Popup built from DOM nodes (textContent), never from HTML strings – point texts come from an API. */
  private popup(p: Point): HTMLElement {
    const el = (tag: string, cls?: string, text?: string | null) => {
      const node = document.createElement(tag);
      if (cls) node.className = cls;
      if (text != null) node.textContent = text;
      return node;
    };
    const box = el('div', 'small');
    const title = el('div', 'fw-semibold');
    title.append(el('code', undefined, p.pointCode));
    box.append(title, el('div', undefined, `${p.streetName ?? ''} ${p.buildingNumber ?? ''}`.trim()));
    box.append(el('div', 'text-muted', `${p.zipCode ?? ''} ${p.city}`.trim()));
    if (p.location) box.append(el('div', 'fst-italic', p.location));
    if (p.openingHours) box.append(el('div', undefined, this.t('map.hours', { hours: p.openingHours })));
    box.append(el('div', undefined, this.t(p.cashOnDelivery ? 'point.codYes' : 'point.codNo')));
    const select = el('button', 'btn btn-sm btn-primary mt-2', this.t('points.choose')) as HTMLButtonElement;
    select.type = 'button';
    select.addEventListener('click', () => this.selected.emit(p));
    box.append(select);
    return box;
  }
}
