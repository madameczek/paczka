import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { ParcelApi } from './parcel-api';

/** HttpTestingController = a fake backend: the test sees each request and answers it by hand. */
describe('ParcelApi', () => {
  let api: ParcelApi;
  let http: HttpTestingController;
  const base = environment.apiBaseUrl;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(ParcelApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('points: the city as a query parameter (encoded)', () => {
    api.points('Kraków').subscribe();

    const req = http.expectOne((r) => r.url === `${base}/points`);
    expect(req.request.params.get('city')).toBe('Kraków');
    req.flush([]);
  });

  it('searchPoints: the text as a query parameter', () => {
    api.searchPoints('łódź 1').subscribe();

    const req = http.expectOne((r) => r.url === `${base}/points/search`);
    expect(req.request.params.get('q')).toBe('łódź 1');
    req.flush([]);
  });

  it('point: the code in the path, escaped', () => {
    api.point('WS 1/2').subscribe();

    http.expectOne(`${base}/points/WS%201%2F2`).flush({});
  });

  it('label: the token in a header, not in the URL', () => {
    api.label('PA00000010016', 'secret').subscribe();

    const req = http.expectOne(`${base}/labels/PA00000010016`);
    expect(req.request.headers.get('Label-Token')).toBe('secret');
    req.flush({});
  });

  it('createLabel: POST /labels with the request as JSON', () => {
    const request = { pointCode: 'WS-1', sender: {}, recipient: {}, boxSize: 'M' as const, packValue: 100, insurance: false };
    api.createLabel(request, 'key-1').subscribe();

    const req = http.expectOne(`${base}/labels`);
    expect(req.request.method).toBe('POST');
    expect(req.request.headers.get('Idempotency-Key')).toBe('key-1');
    expect(req.request.body).toEqual(request);
    req.flush({});
  });
});
