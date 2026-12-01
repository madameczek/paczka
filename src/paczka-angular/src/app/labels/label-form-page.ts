import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, Injector, afterNextRender, computed, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { NgTemplateOutlet } from '@angular/common';
import { map } from 'rxjs';
import { environment } from '../../environments/environment';
import { labelErrors, parseAmount } from '../core/api-errors';
import { SIZE_CARDS, sizeCard } from '../core/box-sizes';
import { I18n, Message, TextKey } from '../core/i18n/i18n';
import { BoxSize, LabelRequest, Party, Point } from '../core/models';
import { ParcelApi } from '../core/parcel-api';
import { PointSearch } from '../points/point-search';
import { PointsDialog } from '../points/points-dialog';
import { LabelSummary } from './label-summary';
import { Stepper } from './stepper';
import { PHONE, POSTCODE, amount, codOffered, errorMessage, nameOrCompany, requiredText, transferDescriptionWithCod } from './label-validators';

/** The checked data of step 1, shown in step 2 and sent from there. */
interface Confirmed {
  request: LabelRequest;
  point: Point;
}

/**
 * Sending a parcel: step 1 = the form, step 2 = its summary (same page, so the typed data stays), step 3 = the label page.
 * The step is in the URL (?step=summary), so the browser's Back button goes from the summary to the form. A *reactive form*: the form's structure lives in this class
 * (`fb.group(...)`), the template only binds to it with `formControlName` – easy to validate and to fill from code.
 */
@Component({
  selector: 'app-label-form-page',
  imports: [ReactiveFormsModule, NgTemplateOutlet, LabelSummary, PointSearch, PointsDialog, Stepper],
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

  readonly sizeCards = SIZE_CARDS;
  /** Only checked here, never sent or stored. */
  readonly consents: { name: string; text: TextKey }[] = [
    { name: 'terms', text: 'form.terms' },
    { name: 'privacy', text: 'form.privacy' },
  ];
  readonly showTestData = !environment.production;

  /** True while the label call runs – the button is disabled, so a double click cannot create two parcels. */
  readonly sending = signal(false);
  /** The last request sent and its idempotency key: a retry of the same data reuses the key, changed data gets a new one. */
  private lastSent: { body: string; key: string } | null = null;

  /** A problem with the whole form (service down, unknown code from the server …). */
  private readonly formMessages = signal<Message[]>([]);
  readonly formError = computed(() => this.formMessages().map(this.i18n.message).join(' ') || null);

  /** The chosen pick-up point; the form keeps its code. */
  readonly point = signal<Point | null>(null);
  /** The code of a link (?code=) could not be turned into a point. */
  readonly linkError = signal<'unknown' | 'unavailable' | null>(null);
  readonly mapOpen = signal(false);

  private readonly confirmed = signal<Confirmed | null>(null);
  private readonly urlStep = toSignal(this.route.queryParamMap.pipe(map((q) => q.get('step'))), { initialValue: null });
  /** Non-null = step 2. A reload or a changed form has nothing confirmed, so it is step 1 again whatever the URL says. */
  readonly summary = computed(() => (this.urlStep() === 'summary' ? this.confirmed() : null));
  readonly step = computed(() => (this.summary() ? 2 : 1));
  /** After a refused request the focus goes to the wrong field, not to the step's heading. */
  private focusError = false;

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
      cashOnDeliveryAmount: ['', [amount(0.01, 9_999.99), codOffered(() => this.point()?.cashOnDelivery)]],
      transferDescription: ['', [Validators.maxLength(100)]],
      insurance: [false],
      orderReference: ['', [Validators.maxLength(100)]],
      terms: [false, Validators.requiredTrue],
      privacy: [false, Validators.requiredTrue],
    },
    { validators: transferDescriptionWithCod },
  );

  private readonly boxSize = toSignal(this.form.controls.boxSize.valueChanges, { initialValue: this.form.controls.boxSize.value });
  readonly card = computed(() => sizeCard(this.boxSize()));

  constructor() {
    const code = this.route.snapshot.queryParamMap.get('code')?.trim();
    if (code) this.loadPoint(code);

    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.confirmed.set(null));

    // a new step on screen: keyboard and screen-reader users start at its heading
    let shown = this.step();
    effect(() => {
      const step = this.step();
      if (step === shown) return;
      shown = step;
      afterNextRender(() => {
        if (this.focusError) return;
        this.host.nativeElement.querySelector<HTMLElement>(`[data-step-heading="${step}"]`)?.focus();
        window.scrollTo({ top: 0 });
      }, { injector: this.injector });
    });
  }

  private loadPoint(code: string): void {
    this.api.point(code).subscribe({
      // a point chosen by hand while the call ran wins
      next: (point) => { if (!this.point()) this.choosePoint(point); },
      error: (e: HttpErrorResponse) => this.linkError.set(e.status === 404 ? 'unknown' : 'unavailable'),
    });
  }

  choosePoint(point: Point): void {
    this.point.set(point);
    this.linkError.set(null);
    this.form.controls.pointCode.setValue(point.pointCode);
    this.form.controls.cashOnDeliveryAmount.updateValueAndValidity(); // its rule depends on the point
  }

  /** Error text for a control in the current language, shown once the field was touched or the form submitted. */
  error(path: string): string | null {
    const control = this.form.get(path);
    const message = control && control.invalid && (control.touched || control.dirty) ? errorMessage(control.errors) : null;
    return message && this.i18n.message(message);
  }

  /** Step 1 → 2, when everything is filled in correctly. */
  next(): void {
    this.formMessages.set([]);
    const point = this.point();
    if (this.form.invalid || !point) {
      this.form.markAllAsTouched();
      this.focusFirstError();
      return;
    }
    this.focusError = false;
    this.confirmed.set({ request: this.toRequest(), point });
    this.router.navigate([], { relativeTo: this.route, queryParams: { step: 'summary' } });
  }

  /** Step 2 → 1; nothing typed is lost. */
  back(): void {
    this.focusError = false;
    this.formMessages.set([]);
    this.router.navigate([], { relativeTo: this.route, queryParams: {} });
  }

  /** Step 2 → 3: creates the parcel. */
  send(): void {
    const request = this.summary()?.request;
    if (!request || this.sending()) return;
    this.formMessages.set([]);
    this.sending.set(true);
    this.api.createLabel(request, this.keyFor(request)).subscribe({
      next: (label) => {
        // the label travels with the navigation state (no second download; kept on reload); a fresh link uses GET
        // the token goes after '#': browsers never send that part to a server
        // replaceUrl: Back from the label opens an empty form, not the summary of a parcel already sent
        this.router.navigate(['/labels', label.parcelNumber], { fragment: label.token, state: { label }, replaceUrl: true });
      },
      error: (e: HttpErrorResponse) => {
        this.sending.set(false);
        const general: Message[] = [];
        let fieldErrors = false;
        for (const { field, message } of labelErrors(e)) {
          // only single fields show their own message; anything else ("sender", unknown keys) goes to the top
          if (field && this.form.get(field) instanceof FormControl) {
            fieldErrors = true;
            if (field === 'pointCode') {
              this.point.set(null);
              this.form.controls.pointCode.setValue('');
            }
            this.setServerError(field, message);
          } else if (!general.some((m) => this.i18n.message(m) === this.i18n.message(message))) {
            general.push(message);
          }
        }
        this.formMessages.set(general);
        this.focusError = true;
        if (fieldErrors) {
          // the wrong fields are in step 1
          this.confirmed.set(null);
          this.router.navigate([], { relativeTo: this.route, queryParams: {}, replaceUrl: true });
        }
        this.focusFirstError();
      },
    });
  }

  /** Development only: made-up data (no real person); the point is chosen by hand. */
  fillTestData(): void {
    this.form.patchValue({
      sender: {
        firstName: 'Anna', lastName: 'Nadawcza', companyName: 'Test Sp. z o.o.', email: 'nadawca.test@example.com',
        phoneNumber: '500600701', streetName: 'Marszałkowska', buildingNumber: '1', postCode: '00-624', city: 'Warszawa',
      },
      recipient: { firstName: 'Jan', lastName: 'Testowy', email: 'odbiorca.test@example.com', phoneNumber: '500600700' },
      packValue: '100',
      orderReference: 'TEST-ANGULAR',
      terms: true,
      privacy: true,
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
        target?.closest('details')?.setAttribute('open', ''); // a field in a closed section cannot get the focus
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
