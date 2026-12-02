import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable, catchError, combineLatest, map, of, switchMap } from 'rxjs';
import { I18n } from '../core/i18n/i18n';
import { LabelResponse } from '../core/models';
import { ParcelApi } from '../core/parcel-api';
import { PdfCanvas, canShowPdf } from './pdf-canvas';
import { Stepper } from './stepper';

type LabelState = { state: 'loading' } | { state: 'ready'; label: LabelResponse } | { state: 'notFound' } | { state: 'noToken' } | { state: 'error' };

/**
 * Step 3 of sending, and the page a label link opens: number, price, point, PDF inline + download.
 * `parcelNumber` comes from the route (/labels/:parcelNumber) via `withComponentInputBinding()` (app.config.ts).
 * Right after creating, the label arrives with the navigation state (the browser keeps it on a reload too);
 * a link opened fresh (new tab, shared link) fetches it with GET /labels/{parcelNumber} and the token after '#'.
 * Never a new parcel.
 *
 * `toObservable(this.parcelNumber)` turns the input into a stream: a new number (the router may reuse this
 * component) starts a new load and `switchMap` cancels the old one; `takeUntilDestroyed` stops it when the page is left.
 */
@Component({
  selector: 'app-label-page',
  imports: [RouterLink, PdfCanvas, Stepper],
  templateUrl: './label-page.html',
})
export class LabelPage {
  private readonly api = inject(ParcelApi);
  private readonly i18n = inject(I18n);
  protected readonly t = this.i18n.t;
  protected readonly money = this.i18n.money;
  private readonly sanitizer = inject(DomSanitizer);

  readonly parcelNumber = input.required<string>();

  private readonly current = signal<LabelState>({ state: 'loading' });
  readonly state = computed(() => this.current().state);
  /** The label came from the form: the steps are shown (not for a link opened later). */
  readonly justCreated = signal(false);
  readonly label = computed(() => {
    const c = this.current();
    return c.state === 'ready' ? c.label : null;
  });

  /** The PDF as a blob: URL – the iframe and the download link use it; freed when replaced or the page is left. */
  readonly pdfUrl = signal<string | null>(null);
  /** The same PDF for pdf.js, where the browser cannot show it in a frame (Chrome on Android). */
  readonly pdfBytes = signal<Uint8Array | null>(null);
  protected readonly showInFrame = canShowPdf();
  /** Angular blocks unknown URLs in [src] of an iframe; our own blob: URL is marked as trusted. */
  readonly safePdfUrl = computed<SafeResourceUrl | null>(() => {
    const url = this.pdfUrl();
    return url ? this.sanitizer.bypassSecurityTrustResourceUrl(url) : null;
  });

  constructor() {
    const passed = inject(Router).currentNavigation()?.extras.state?.['label'] as LabelResponse | undefined;

    combineLatest([toObservable(this.parcelNumber), inject(ActivatedRoute).fragment])
      .pipe(
        switchMap(([n, token]): Observable<LabelState> => {
          this.current.set({ state: 'loading' });
          this.justCreated.set(passed?.parcelNumber === n);
          if (passed?.parcelNumber === n) return of({ state: 'ready', label: passed });
          if (!token) return of({ state: 'noToken' });
          return this.api.label(n, token).pipe(
            map((label): LabelState => ({ state: 'ready', label })),
            catchError((e: HttpErrorResponse) => of<LabelState>(e.status === 404 ? { state: 'notFound' } : { state: 'error' })),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((s) => {
        this.setPdf(s.state === 'ready' ? s.label.pdf : null);
        this.current.set(s);
      });

    inject(DestroyRef).onDestroy(() => this.setPdf(null));
  }

  private setPdf(base64: string | null): void {
    const old = this.pdfUrl();
    if (old) URL.revokeObjectURL(old);
    if (!base64) {
      this.pdfUrl.set(null);
      this.pdfBytes.set(null);
      return;
    }
    const bytes = Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
    this.pdfBytes.set(bytes);
    this.pdfUrl.set(URL.createObjectURL(new Blob([bytes], { type: 'application/pdf' })));
  }
}
