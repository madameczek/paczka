import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { NgTemplateOutlet } from '@angular/common';
import { catchError, debounceTime, distinctUntilChanged, map, of, startWith, switchMap } from 'rxjs';
import { environment } from '../../environments/environment';
import { labelErrors, parseAmount } from '../core/api-errors';
import { I18n, Message } from '../core/i18n/i18n';
import { BoxSize, LabelRequest, Party, Point } from '../core/models';
import { ParcelApi } from '../core/parcel-api';
import { PHONE, POSTCODE, amount, errorMessage, nameOrCompany, requiredText, transferDescriptionWithCod } from './label-validators';

/** Lookup state of the point code field. */
type PointLookup = { state: 'empty' } | { state: 'loading' } | { state: 'found'; point: Point } | { state: 'unknown' } | { state: 'unavailable' };

/**
 * The label form (arch §4 / D28). A *reactive form*: the form's structure lives in this class
 * (`fb.group(...)`), the template only binds to it with `formControlName` – easy to validate and to fill from code.
 */
@Component({
  selector: 'app-label-form-page',
  imports: [ReactiveFormsModule, RouterLink, NgTemplateOutlet],
  templateUrl: './label-form-page.html',
})
export class LabelFormPage {
  private readonly api = inject(ParcelApi);
  private readonly i18n = inject(I18n);
  protected readonly t = this.i18n.t;
  protected readonly money = this.i18n.money;
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder).nonNullable;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** The same values as SizeCards.cs in the API. */
  readonly boxSizes: { size: BoxSize; dimensions: string; maxWeight: number; price: number }[] = [
    { size: 'S', dimensions: '8 × 38 × 60 cm', maxWeight: 5, price: 11.9 },
    { size: 'M', dimensions: '19 × 38 × 60 cm', maxWeight: 15, price: 13.9 },
    { size: 'L', dimensions: '38 × 38 × 60 cm', maxWeight: 25, price: 16.9 },
  ];
  readonly showTestData = !environment.production;

  /** True while the label call runs – the button is disabled, so a double click cannot create two parcels (E11). */
  readonly sending = signal(false);
  /** The last request sent and its idempotency key: a retry of the same data reuses the key, changed data gets a new one. */
  private lastSent: { body: string; key: string } | null = null;

  /** A problem with the whole form (service down, unknown code from the server …). */
  private readonly formMessages = signal<Message[]>([]);
  readonly formError = computed(() => this.formMessages().map(this.i18n.message).join(' ') || null);
  readonly lookup = signal<PointLookup>({ state: 'empty' });

  private party(sender: boolean): FormGroup {
    const req = sender ? [requiredText] : [];
    return this.fb.group(
      {
        firstName: ['', [Validators.maxLength(50)]],
        lastName: ['', [Validators.maxLength(50)]],
        companyName: ['', [Validators.maxLength(100)]],
        email: ['', [...req, Validators.email, Validators.maxLength(254)]],
        phoneNumber: ['', [requiredText, Validators.maxLength(20), pattern(PHONE, 'phone')]],
        streetName: ['', [...req, Validators.maxLength(60)]],
        buildingNumber: ['', [...req, Validators.maxLength(20)]],
        flatNumber: ['', [Validators.maxLength(20)]],
        city: ['', [...req, Validators.maxLength(50)]],
        postCode: ['', [...req, pattern(POSTCODE, 'postcode')]],
      },
      { validators: nameOrCompany },
    );
  }

  readonly form = this.fb.group(
    {
      pointCode: ['', [requiredText, Validators.maxLength(15)]],
      sender: this.party(true),
      recipient: this.party(false),
      boxSize: ['M' as BoxSize, requiredText],
      packValue: ['0', [requiredText, amount(0, 999_999)]],
      cashOnDeliveryAmount: ['', [amount(0.01, 9_999.99)]],
      transferDescription: ['', [Validators.maxLength(100)]],
      insurance: [false],
      orderReference: ['', [Validators.maxLength(100)]],
    },
    { validators: transferDescriptionWithCod },
  );

  constructor() {
    const code = this.route.snapshot.queryParamMap.get('code');
    if (code) this.form.controls.pointCode.setValue(code);

    // typed or selected code → show the point (or "unknown") – debounced, the latest answer wins (switchMap)
    this.form.controls.pointCode.valueChanges
      .pipe(
        startWith(this.form.controls.pointCode.value),
        map((c) => c.trim()),
        debounceTime(300),
        distinctUntilChanged(),
        switchMap((c) => {
          if (!c) return of<PointLookup>({ state: 'empty' });
          this.lookup.set({ state: 'loading' });
          return this.api.point(c).pipe(
            map((point): PointLookup => ({ state: 'found', point })),
            catchError((e: HttpErrorResponse) => of<PointLookup>(e.status === 404 ? { state: 'unknown' } : { state: 'unavailable' })),
          );
        }),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((result) => {
        this.lookup.set(result);
        // the code as the API spells it ("ws-…" → "WS-…")
        if (result.state === 'found' && result.point.pointCode !== this.form.controls.pointCode.value) {
          this.form.controls.pointCode.setValue(result.point.pointCode, { emitEvent: false });
        }
      });
  }

  /** Error text for a control in the current language, shown once the field was touched or the form submitted. */
  error(path: string): string | null {
    const control = this.form.get(path);
    const message = control && control.invalid && (control.touched || control.dirty) ? errorMessage(control.errors) : null;
    return message && this.i18n.message(message);
  }

  submit(): void {
    this.formMessages.set([]);
    if (this.lookup().state === 'unknown') {
      this.setServerError('pointCode', { key: 'error.unknownPoint' });
    }
    if (this.form.invalid || this.sending()) {
      this.form.markAllAsTouched();
      this.focusFirstError();
      return;
    }
    this.sending.set(true);
    const request = this.toRequest();
    this.api.createLabel(request, this.keyFor(request)).subscribe({
      next: (label) => {
        // the label travels with the navigation state (no second download; kept on reload); a fresh link uses GET
        // the token goes after '#': browsers never send that part to a server
        this.router.navigate(['/labels', label.parcelNumber], { fragment: label.token, state: { label } });
      },
      error: (e: HttpErrorResponse) => {
        this.sending.set(false);
        const general: Message[] = [];
        for (const { field, message } of labelErrors(e)) {
          // only single fields show their own message; anything else ("sender", unknown keys) goes to the top
          if (field && this.form.get(field) instanceof FormControl) {
            this.setServerError(field, message);
          } else if (!general.some((m) => this.i18n.message(m) === this.i18n.message(message))) {
            general.push(message);
          }
        }
        this.formMessages.set(general);
        this.focusFirstError();
      },
    });
  }

  /** Development only: made-up data (no real person). */
  fillTestData(): void {
    this.form.patchValue({
      pointCode: this.form.controls.pointCode.value || 'ZZ-900001',
      sender: {
        firstName: 'Anna', lastName: 'Nadawcza', companyName: 'Test Sp. z o.o.', email: 'nadawca.test@example.com',
        phoneNumber: '500600701', streetName: 'Marszałkowska', buildingNumber: '1', postCode: '00-624', city: 'Warszawa',
      },
      recipient: { firstName: 'Jan', lastName: 'Testowy', email: 'odbiorca.test@example.com', phoneNumber: '500600700' },
      packValue: '100',
      orderReference: 'TEST-ANGULAR',
    });
  }

  /**
   * Keyboard / screen-reader users land on the first wrong field (or the message at the top).
   * `afterNextRender` waits until Angular has drawn the error classes – only then can we find the field.
   */
  private focusFirstError(): void {
    afterNextRender(
      () => {
        const target = this.host.nativeElement.querySelector<HTMLElement>('[data-testid="form-error"], .is-invalid');
        target?.focus();
        target?.scrollIntoView({ block: 'center' });
      },
      { injector: this.injector },
    );
  }

  private setServerError(path: string, message: Message): void {
    const control: AbstractControl | null = this.form.get(path);
    control?.setErrors({ ...(control.errors ?? {}), server: message });
    control?.markAsTouched();
  }

  private keyFor(request: LabelRequest): string {
    const body = JSON.stringify(request);
    if (this.lastSent?.body !== body) {
      this.lastSent = { body, key: crypto.randomUUID() };
    }
    return this.lastSent.key;
  }

  private toRequest(): LabelRequest {
    const v = this.form.getRawValue();
    const text = (s: string) => (s.trim() === '' ? null : s.trim());
    const party = (p: Record<string, string>): Party => Object.fromEntries(Object.entries(p).map(([k, s]) => [k, text(s)]));
    return {
      pointCode: v.pointCode.trim(),
      sender: party(v.sender as Record<string, string>),
      recipient: party(v.recipient as Record<string, string>),
      boxSize: v.boxSize,
      packValue: parseAmount(v.packValue) ?? 0,
      cashOnDeliveryAmount: parseAmount(v.cashOnDeliveryAmount),
      transferDescription: text(v.transferDescription),
      insurance: v.insurance,
      orderReference: text(v.orderReference),
    };
  }
}

/** Validators.pattern with our own error key (so the message can be specific). */
function pattern(regex: RegExp, key: string) {
  return (control: AbstractControl) => {
    const value = (control.value as string)?.trim();
    return !value || regex.test(value) ? null : { [key]: true };
  };
}
