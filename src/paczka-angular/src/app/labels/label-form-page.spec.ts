import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Component } from '@angular/core';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { I18n } from '../core/i18n/i18n';
import { Point } from '../core/models';
import { environment } from '../../environments/environment';
import { LabelFormPage } from './label-form-page';

@Component({ template: '' })
class Empty {}

describe('LabelFormPage', () => {
  const base = environment.apiBaseUrl;
  const point: Point = { pointCode: 'ZZ-900001', pointId: 900001, city: 'Testowo', cashOnDelivery: false, available: true };
  const label = { parcelNumber: 'PA00000010016', token: 'secret', price: 13.9, pdf: 'JVBERg==', pointCode: 'ZZ-900001', pointId: 900001 };
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  /** The page through a real router: the step lives in the URL. */
  async function create(url = '/') {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(), provideHttpClientTesting(),
        provideRouter([{ path: '', component: LabelFormPage }, { path: 'labels/:n', component: Empty }]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
    return harness.navigateByUrl(url, LabelFormPage);
  }

  /** Test data + point → step 2. */
  async function toSummary(page: LabelFormPage) {
    page.choosePoint(point);
    page.fillTestData();
    page.next();
    await harness.fixture.whenStable();
  }

  const post = () => http.expectOne(`${base}/labels`);

  beforeEach(() => {
    vi.stubGlobal('scrollTo', () => {}); // not in jsdom
    Element.prototype.scrollIntoView = () => {};
  });
  afterEach(() => http.verify());

  it('empty form: step 1 stays, the fields show their errors', async () => {
    const page = await create();

    page.next();

    expect(page.step()).toBe(1);
    expect(page.error('pointCode')).toBe('Pole wymagane.');
    expect(page.error('sender.email')).toBe('Pole wymagane.');
    expect(page.error('recipient.phoneNumber')).toBe('Pole wymagane.');
  });

  it('each consent is required', async () => {
    const page = await create();
    page.choosePoint(point);
    page.fillTestData();
    page.form.controls.privacy.setValue(false);

    page.next();

    expect(page.step()).toBe(1);
    expect(page.error('terms')).toBeNull();
    expect(page.error('privacy')).toBe('Pole wymagane.');
  });

  it('valid form: step 2 shows it and nothing is sent yet; the consents are not part of the request', async () => {
    const page = await create();

    await toSummary(page);

    expect(page.step()).toBe(2);
    expect(TestBed.inject(Router).url).toBe('/?step=summary');
    http.expectNone(`${base}/labels`);
    expect(page.summary()!.request.pointCode).toBe('ZZ-900001');
    expect(Object.keys(page.summary()!.request)).not.toContain('terms');
    expect(harness.routeNativeElement!.textContent).toContain('odbiorca.test@example.com');
  });

  it('back to step 1 keeps what was typed', async () => {
    const page = await create();
    await toSummary(page);

    page.back();
    await harness.fixture.whenStable();

    expect(page.step()).toBe(1);
    expect(harness.routeNativeElement!.querySelector<HTMLInputElement>('[id="sender.email"]')!.value).toBe('nadawca.test@example.com');
  });

  it('a form changed after going back is not shown as confirmed (browser Forward)', async () => {
    const page = await create();
    await toSummary(page);
    page.back();
    await harness.fixture.whenStable();
    page.form.controls.boxSize.setValue('L');

    await harness.navigateByUrl('/?step=summary');

    expect(page.step()).toBe(1);
  });

  it('?step=summary opened directly: step 1', async () => {
    expect((await create('/?step=summary')).step()).toBe(1);
  });

  it('?code= of a link: the point is chosen; an unknown code is reported', async () => {
    const page = await create('/?code=zz-900001');
    http.expectOne(`${base}/points/zz-900001`).flush(point);
    expect(page.point()).toEqual(point);
    expect(page.form.controls.pointCode.value).toBe('ZZ-900001');

    TestBed.resetTestingModule();
    const other = await create('/?code=XX-1');
    http.expectOne(`${base}/points/XX-1`).flush(null, { status: 404, statusText: 'Not Found' });
    expect(other.linkError()).toBe('unknown');
  });

  it('the price follows the size', async () => {
    const page = await create();

    page.form.controls.boxSize.setValue('S');
    await harness.fixture.whenStable();

    expect(harness.routeNativeElement!.querySelector('[data-testid="total"]')!.textContent).toBe('11,90 zł');
  });

  it('cash on delivery only at a point that offers it: the error comes and goes with the point', async () => {
    const page = await create();
    const other: Point = { ...point, pointCode: 'ZZ-900002', cashOnDelivery: true };
    page.fillTestData();
    page.form.patchValue({ cashOnDeliveryAmount: '45,50', transferDescription: 'T' });
    page.form.controls.cashOnDeliveryAmount.markAsTouched();
    expect(page.error('cashOnDeliveryAmount')).toBeNull();

    page.choosePoint(point);
    expect(page.error('cashOnDeliveryAmount')).toBe('Ten punkt nie obsługuje pobrania. Wybierz inny punkt albo usuń kwotę.');
    page.next();
    expect(page.step()).toBe(1);

    page.choosePoint(other);
    expect(page.error('cashOnDeliveryAmount')).toBeNull();
    page.next();
    await harness.fixture.whenStable();
    expect(page.step()).toBe(2);
  });

  it('422 COD_NOT_AVAILABLE (the point changed meanwhile): back to step 1, the error on the amount, the point stays', async () => {
    const page = await create();
    page.form.patchValue({ cashOnDeliveryAmount: '45,50', transferDescription: 'T' });
    page.choosePoint({ ...point, cashOnDelivery: true });
    page.fillTestData();
    page.next();
    await harness.fixture.whenStable();

    page.send();
    post().flush({ code: 'COD_NOT_AVAILABLE' }, { status: 422, statusText: 'Unprocessable' });
    await harness.fixture.whenStable();

    expect(page.step()).toBe(1);
    expect(page.point()).not.toBeNull();
    expect(page.error('cashOnDeliveryAmount')).toContain('Ten punkt nie obsługuje pobrania');
  });

  it('422 about the point: back to step 1, the point is gone, its error on the field', async () => {
    const page = await create();
    await toSummary(page);

    page.send();
    expect(page.sending()).toBe(true);
    post().flush({ code: 'POINT_NOT_FOUND' }, { status: 422, statusText: 'Unprocessable' });
    await harness.fixture.whenStable();

    expect(page.sending()).toBe(false);
    expect(page.step()).toBe(1);
    expect(page.point()).toBeNull();
    expect(page.error('pointCode')).toBe('Nieznany punkt odbioru.');
    page.choosePoint(point);
    expect(page.error('pointCode')).toBeNull();
  });

  it('a problem with the whole request (no connection): step 2 stays, so it can be sent again', async () => {
    const page = await create();
    await toSummary(page);

    page.send();
    post().error(new ProgressEvent('error'));
    await harness.fixture.whenStable();

    expect(page.step()).toBe(2);
    expect(page.formError()).toBe('Brak połączenia z serwisem etykiet. Spróbuj ponownie.');
  });

  it('a second click while the first call runs sends nothing', async () => {
    const page = await create();
    await toSummary(page);

    page.send();
    page.send();

    post().flush(label, { status: 201, statusText: 'Created' });
  });

  it('201: goes to the label page with the label (no second download); replaces the summary in the history', async () => {
    const page = await create();
    await toSummary(page);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    page.send();
    post().flush(label, { status: 201, statusText: 'Created' });

    expect(navigate).toHaveBeenCalledWith(['/labels', 'PA00000010016'], { fragment: 'secret', state: { label }, replaceUrl: true });
  });

  it('a retry of the same data keeps the idempotency key; changed data gets a new one', async () => {
    const page = await create();
    const sendAndFail = () => {
      page.send();
      const req = post();
      req.error(new ProgressEvent('error'));
      return req.request.headers.get('Idempotency-Key');
    };

    await toSummary(page);
    const first = sendAndFail();
    const retry = sendAndFail();
    page.back();
    await toSummary(page); // unchanged data, confirmed again
    const again = sendAndFail();
    page.back();
    page.form.controls.packValue.setValue('250');
    page.next();
    await harness.fixture.whenStable();
    const changed = sendAndFail();

    expect(first).toMatch(/^[0-9a-f-]{36}$/);
    expect(retry).toBe(first);
    expect(again).toBe(first);
    expect(changed).not.toBe(first);
  });

  it('an error shown already follows the language (field and form)', async () => {
    const page = await create();
    await toSummary(page);
    page.send();
    post().flush({ errors: { 'Sender.Email': ['Required.'], Sender: ['Required.'] } }, { status: 400, statusText: 'Bad Request' });
    expect(page.error('sender.email')).toBe('Pole wymagane.');

    TestBed.inject(I18n).use('en');

    expect(page.error('sender.email')).toBe('Required field.');
    expect(page.formError()).toBe('Required field.');
    localStorage.clear();
  });

  it('package value of spaces only is "required", not silently 0', async () => {
    const page = await create();
    page.choosePoint(point);
    page.fillTestData();
    page.form.controls.packValue.setValue('   ');

    page.next();

    expect(page.step()).toBe(1);
    expect(page.error('packValue')).toBe('Pole wymagane.');
  });

  it('400 with several general errors: all shown at the top; a group key does not block the form invisibly', async () => {
    const page = await create();
    await toSummary(page);

    page.send();
    post().flush(
      { errors: { Sender: ['Required.'], '$.packValue': ['Value out of range.'] } },
      { status: 400, statusText: 'Bad Request' },
    );

    expect(page.formError()).toContain('Pole wymagane.');
    expect(page.formError()).toContain('Wartość poza zakresem.');
    expect(page.form.controls.sender.errors).toBeNull();
  });
});
