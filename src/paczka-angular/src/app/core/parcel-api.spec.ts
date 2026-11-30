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

  it('point: the code in the path, escaped', () => {
    api.point('WS 1/2').subscribe();

    http.expectOne(`${base}/points/WS%201%2F2`).flush({});
  });

  it('createLabel: POST /labels with the request as JSON', () => {
    const request = { pointCode: 'WS-1', sender: {}, recipient: {}, boxSize: 'M' as const, packValue: 100, insurance: false };
    api.createLabel(request).subscribe();

    const req = http.expectOne(`${base}/labels`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush({});
  });
});
