import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { I18n } from '../core/i18n/i18n';
import { environment } from '../../environments/environment';
import { LabelFormPage } from './label-form-page';

describe('LabelFormPage', () => {
  const base = environment.apiBaseUrl;
  let http: HttpTestingController;

  async function create() {
    TestBed.configureTestingModule({
      imports: [LabelFormPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(LabelFormPage);
    await fixture.whenStable();
    return fixture;
  }

  afterEach(() => http.verify());

  it('empty form: nothing is sent, the fields show their errors', async () => {
    const fixture = await create();

    fixture.componentInstance.submit();
    fixture.detectChanges();

    http.expectNone(`${base}/labels`);
    expect(fixture.componentInstance.error('sender.email')).toBe('Pole wymagane.');
    expect(fixture.componentInstance.error('recipient.phoneNumber')).toBe('Pole wymagane.');
  });

  it('422 from the server: the API code on its field, the button usable again', async () => {
    const fixture = await create();
    const page = fixture.componentInstance;
    page.fillTestData();

    page.submit();
    expect(page.sending()).toBe(true);
    http.expectOne(`${base}/labels`).flush({ code: 'POINT_NOT_FOUND' }, { status: 422, statusText: 'Unprocessable' });

    expect(page.sending()).toBe(false);
    expect(page.error('pointCode')).toBe('Nieznany punkt odbioru.');
  });

  it('a second click while the first call runs sends nothing (E11)', async () => {
    const fixture = await create();
    const page = fixture.componentInstance;
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    page.fillTestData();

    page.submit();
    page.submit();

    http.expectOne(`${base}/labels`).flush({ parcelNumber: 'PA00000010016', token: 'secret', price: 13.9, pdf: '', pointCode: 'ZZ-900001', pointId: 900001 }, { status: 201, statusText: 'Created' });
  });

  it('201: goes to the label page with the label (no second download)', async () => {
    const fixture = await create();
    const page = fixture.componentInstance;
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    page.fillTestData();

    page.submit();
    const label = { parcelNumber: 'PA00000010016', token: 'secret', price: 13.9, pdf: 'JVBERg==', pointCode: 'ZZ-900001', pointId: 900001 };
    http.expectOne(`${base}/labels`).flush(label, { status: 201, statusText: 'Created' });

    expect(navigate).toHaveBeenCalledWith(['/labels', 'PA00000010016'], { fragment: 'secret', state: { label } });
  });

  it('a retry of the same data keeps the idempotency key; changed data gets a new one', async () => {
    const fixture = await create();
    const page = fixture.componentInstance;
    page.fillTestData();
    const sendAndFail = () => {
      page.submit();
      const req = http.expectOne(`${base}/labels`);
      req.error(new ProgressEvent('error'));
      return req.request.headers.get('Idempotency-Key');
    };

    const first = sendAndFail();
    const retry = sendAndFail();
    page.form.controls.packValue.setValue('250');
    const changed = sendAndFail();

    expect(first).toMatch(/^[0-9a-f-]{36}$/);
    expect(retry).toBe(first);
    expect(changed).not.toBe(first);
  });

  it('an error shown already follows the language (field and form)', async () => {
    const fixture = await create();
    const page = fixture.componentInstance;
    page.fillTestData();
    page.submit();
    http.expectOne(`${base}/labels`).flush({ errors: { 'Sender.Email': ['Required.'], Sender: ['Required.'] } }, { status: 400, statusText: 'Bad Request' });
    expect(page.error('sender.email')).toBe('Pole wymagane.');

    TestBed.inject(I18n).use('en');

    expect(page.error('sender.email')).toBe('Required field.');
    expect(page.formError()).toBe('Required field.');
    localStorage.clear();
  });

  it('package value of spaces only is "required", not silently 0', async () => {
    const fixture = await create();
    const page = fixture.componentInstance;
    page.fillTestData();
    page.form.controls.packValue.setValue('   ');

    page.submit();

    http.expectNone(`${base}/labels`);
    expect(page.error('packValue')).toBe('Pole wymagane.');
  });

  it('400 with several general errors: all shown at the top; a group key does not block the form invisibly', async () => {
    const fixture = await create();
    const page = fixture.componentInstance;
    page.fillTestData();

    page.submit();
    http.expectOne(`${base}/labels`).flush(
      { errors: { Sender: ['Required.'], '$.packValue': ['Value out of range.'] } },
      { status: 400, statusText: 'Bad Request' },
    );

    expect(page.formError()).toContain('Pole wymagane.');
    expect(page.formError()).toContain('Wartość poza zakresem.');
    expect(page.form.controls.sender.errors).toBeNull();
  });
});

