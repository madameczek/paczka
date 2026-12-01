import { Component, computed, inject, linkedSignal, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
import { I18n } from '../core/i18n/i18n';
import { ParcelApi } from '../core/parcel-api';
import { Point } from '../core/models';
import { MapBounds, PointsMap } from './points-map';

/**
 * Points of a city: city field → map + list (linked both ways) → "Wybierz" opens the label form.
 * The city lives in the URL (?city=Warszawa), so the page can be reloaded or shared.
 * Angular concepts: `signal` = a value the template reacts to; `computed` = a value derived from signals;
 * `toSignal` = turns an Observable (HTTP call, route parameters) into a signal.
 */
@Component({
  selector: 'app-points-page',
  imports: [RouterLink, PointsMap],
  templateUrl: './points-page.html',
})
export class PointsPage {
  private readonly api = inject(ParcelApi);
  protected readonly t = inject(I18n).t;
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly mapView = viewChild(PointsMap);

  /** The city from the URL. */
  readonly city = toSignal(this.route.queryParamMap.pipe(map((q) => q.get('city')?.trim() || null)), { initialValue: null });
  /** The text in the city field: the user types into it, and it resets to the URL's city on back / forward. */
  readonly typedCity = linkedSignal(() => this.city() ?? '');

  /** All cities for the field's suggestions; `null` while loading, 'error' when the API did not answer. */
  readonly cities = toSignal(
    this.api.cities().pipe(catchError(() => of('error' as const))),
    { initialValue: null },
  );

  /**
   * Points of the current city; reloaded when the city changes (switchMap cancels a slower previous call).
   * 'loading' first – an empty list would read as "no points" while the answer is still on its way.
   */
  readonly points = toSignal(
    this.route.queryParamMap.pipe(
      map((q) => q.get('city')?.trim() || null),
      switchMap((city) =>
        city
          ? this.api.points(city).pipe(
              startWith('loading' as const),
              catchError(() => of('error' as const)),
            )
          : of([] as Point[]),
      ),
    ),
    { initialValue: 'loading' as Point[] | 'loading' | 'error' },
  );

  readonly filter = signal('');
  readonly activeCode = signal<string | null>(null);
  readonly followMap = signal(true);

  readonly pointList = computed(() => (Array.isArray(this.points()) ? (this.points() as Point[]) : []));
  // (declared after pointList: field initialisers run top to bottom)
  /**
   * Visible map area after the user's last move; `null` = whole city.
   * `linkedSignal` = a signal you can set, which also resets itself when its source changes:
   * a new city (new point list) → back to `null`, so the old city's area never hides the new points.
   */
  readonly mapBounds = linkedSignal<Point[], MapBounds | null>({ source: this.pointList, computation: () => null });
  /** Table rows: the text filter, then (if on) only the points inside the visible map area. */
  readonly filtered = computed(() => {
    const q = this.filter().trim().toLowerCase();
    const b = this.followMap() ? this.mapBounds() : null;
    return this.pointList().filter(
      (p) =>
        (!q || `${p.pointCode} ${p.streetName ?? ''} ${p.buildingNumber ?? ''} ${p.zipCode ?? ''}`.toLowerCase().includes(q)) &&
        (!b || isInside(p, b)),
    );
  });

  show(): void {
    const city = this.typedCity().trim();
    if (city) {
      this.router.navigate([], { queryParams: { city } });
    }
  }

  /** Row click (not the "Wybierz" link) → zoom the map to the point. */
  showOnMap(point: Point): void {
    this.activeCode.set(point.pointCode);
    this.mapView()?.focus(point.pointCode);
  }

  select(code: string): void {
    this.router.navigate(['/labels/new'], { queryParams: { code } });
  }

  hasCoordinates(p: Point): boolean {
    return p.latitude != null && p.longitude != null;
  }
}

/** Point inside the map area; points without coordinates are not on the map, so not "visible" either. */
export function isInside(p: Point, b: MapBounds): boolean {
  return p.latitude != null && p.longitude != null
    && p.latitude >= b.south && p.latitude <= b.north && p.longitude >= b.west && p.longitude <= b.east;
}
