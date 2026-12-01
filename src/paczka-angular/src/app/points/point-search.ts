import { Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { Observable, catchError, debounceTime, map, of, startWith, switchMap } from 'rxjs';
import { I18n } from '../core/i18n/i18n';
import { Point } from '../core/models';
import { ParcelApi } from '../core/parcel-api';

/** The API's minimum (SearchPointsQuery.MinLength). */
export const MIN_SEARCH = 3;

/** `query` = the text the answer belongs to: an answer for an older text is not shown. */
type Search = { state: 'idle' | 'loading' | 'error'; query: string } | { state: 'done'; query: string; points: Point[] };

/**
 * Point search: type at least 3 letters, pick a point from the suggestions with the mouse or ↑ ↓ Enter (Esc closes).
 * An accessible "combobox": the focus stays in the input, `aria-activedescendant` tells screen readers which option is marked.
 */
@Component({
  selector: 'app-point-search',
  template: `
    <div class="position-relative">
      <input #box class="form-control" type="text" role="combobox" autocomplete="off" maxlength="100"
             aria-autocomplete="list" aria-required="true" [id]="inputId()" [attr.aria-controls]="listId()" [attr.aria-expanded]="open()"
             [attr.aria-activedescendant]="open() && active() >= 0 ? listId() + '-' + active() : null"
             [placeholder]="t('search.placeholder')"
             [class.is-invalid]="error()" [attr.aria-invalid]="!!error()" [attr.aria-describedby]="describedBy()"
             [value]="query()" (input)="type(box.value)" (keydown)="key($event)" (focus)="closed.set(false)" (blur)="closed.set(true)" />
      <!-- mousedown would move the focus out of the input and close the list before the click arrives -->
      <ul class="list-group position-absolute w-100 shadow suggestions" role="listbox" [id]="listId()" [hidden]="!open()"
          [attr.aria-label]="t('form.point')" (mousedown)="$event.preventDefault()">
        @for (p of points(); track p.pointCode; let i = $index) {
          <li class="list-group-item list-group-item-action" role="option" [id]="listId() + '-' + i"
              [class.marked]="i === active()" [attr.aria-selected]="i === active()" (click)="choose(p)">
            <span class="fw-semibold">{{ p.city }}</span>, {{ p.streetName }} {{ p.buildingNumber }}
            <span class="small text-body-secondary">{{ p.zipCode }} · {{ p.pointCode }}@if (p.cashOnDelivery) { · {{ t('point.cod') }} }</span>
          </li>
        }
      </ul>
    </div>
    @if (error(); as message) {
      <div class="invalid-feedback d-block" [id]="inputId() + '-error'">{{ message }}</div>
    }
    <div class="form-text" role="status" [id]="inputId() + '-hint'">{{ status() }}</div>
  `,
  styles: `
    .suggestions { z-index: 1000; max-height: 18rem; overflow-y: auto; }
    .suggestions li { cursor: pointer; }
    .suggestions li.marked { background: #ffedd5; }
  `,
})
export class PointSearch {
  private readonly api = inject(ParcelApi);
  protected readonly t = inject(I18n).t;

  readonly inputId = input.required<string>();
  /** The form's error for this field (shown under the input). */
  readonly error = input<string | null>(null);
  readonly selected = output<Point>();

  readonly query = signal('');
  protected readonly closed = signal(true);

  /** Typed text → suggestions: waits for a pause in typing (debounce); a newer text cancels the older call (switchMap). */
  private readonly search = toSignal(
    toObservable(this.query).pipe(
      map((q) => q.trim()),
      debounceTime(250),
      switchMap((query): Observable<Search> =>
        query.length < MIN_SEARCH
          ? of({ state: 'idle', query })
          : this.api.searchPoints(query).pipe(
              map((points): Search => ({ state: 'done', query, points })),
              startWith<Search>({ state: 'loading', query }),
              catchError(() => of<Search>({ state: 'error', query })),
            ),
      ),
    ),
    { initialValue: { state: 'idle', query: '' } as Search },
  );

  /** The answer for the text as it is now; while the user types on, the old suggestions are gone. */
  private readonly current = computed((): Search => {
    const query = this.query().trim();
    const s = this.search();
    if (query.length < MIN_SEARCH) return { state: 'idle', query };
    return s.query === query ? s : { state: 'loading', query };
  });
  readonly points = computed(() => {
    const c = this.current();
    return c.state === 'done' ? c.points : [];
  });
  readonly open = computed(() => !this.closed() && this.points().length > 0);
  /** Marked suggestion; -1 = none. Back to none whenever the suggestions change. */
  readonly active = linkedSignal<Point[], number>({ source: this.points, computation: () => -1 });

  protected readonly listId = computed(() => `${this.inputId()}-list`);
  protected readonly describedBy = computed(() => (this.error() ? `${this.inputId()}-error ` : '') + `${this.inputId()}-hint`);
  protected readonly status = computed(() => {
    const c = this.current();
    switch (c.state) {
      case 'idle': return this.t('search.hint');
      case 'loading': return this.t('search.loading');
      case 'error': return this.t('search.error');
      case 'done': return c.points.length ? this.t('search.found', { count: c.points.length }) : this.t('search.none');
    }
  });

  type(text: string): void {
    this.query.set(text);
    this.closed.set(false);
  }

  key(event: KeyboardEvent): void {
    const count = this.points().length;
    if (event.key === 'Enter') {
      event.preventDefault(); // Enter in this field chooses a point, it never submits the form
      const point = this.open() ? this.points()[this.active()] : undefined;
      if (point) this.choose(point);
    } else if (event.key === 'Escape') {
      this.closed.set(true);
    } else if ((event.key === 'ArrowDown' || event.key === 'ArrowUp') && count) {
      event.preventDefault();
      this.closed.set(false);
      const step = event.key === 'ArrowDown' ? 1 : -1;
      this.active.update((i) => (i < 0 ? (step > 0 ? 0 : count - 1) : (i + step + count) % count));
      // keep the marked option visible in the scrolling list
      document.getElementById(`${this.listId()}-${this.active()}`)?.scrollIntoView?.({ block: 'nearest' });
    }
  }

  choose(point: Point): void {
    this.query.set('');
    this.closed.set(true);
    this.selected.emit(point);
  }
}
