import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { map } from 'rxjs';
import { I18n } from '../core/i18n/i18n';
import { Point } from '../core/models';
import { PointsBrowser } from './points-browser';

/** All points by city. The city lives in the URL (?city=Warszawa), so the page can be reloaded or shared. */
@Component({
  selector: 'app-points-page',
  imports: [PointsBrowser],
  template: `
    <h1 class="h3 mb-1">{{ t('points.heading') }}</h1>
    <p class="text-muted">{{ t('points.intro') }}</p>
    <app-points-browser [city]="city()" (cityChange)="show($event)" (selected)="select($event)" />
  `,
})
export class PointsPage {
  protected readonly t = inject(I18n).t;
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  /** The city from the URL. */
  readonly city = toSignal(this.route.queryParamMap.pipe(map((q) => q.get('city')?.trim() ?? '')), { initialValue: '' });

  show(city: string): void {
    this.router.navigate([], { queryParams: { city } });
  }

  /** "Wybierz" → the form with this point. */
  select(point: Point): void {
    this.router.navigate(['/'], { queryParams: { code: point.pointCode } });
  }
}
