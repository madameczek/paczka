import { HttpClient, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { LabelRequest, LabelResponse, Point } from './models';

/**
 * The one service for the REST API (src/paczka-angular/CLAUDE.md: one service per API).
 * `@Service()` (Angular 22; older code writes `@Injectable({ providedIn: 'root' })`) = Angular creates one instance
 * for the whole app and hands it to anyone who asks for it with `inject(ParcelApi)` – no registration needed.
 */
@Service()
export class ParcelApi {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBaseUrl;

  /** Cities that have points, sorted in Polish order. */
  cities(): Observable<string[]> {
    return this.http.get<string[]>(`${this.base}/cities`);
  }

  /** Points of one city (case-insensitive on the server). */
  points(city: string): Observable<Point[]> {
    return this.http.get<Point[]>(`${this.base}/points`, { params: new HttpParams().set('city', city) });
  }

  /** Points matching a typed text (at least 3 characters, at most 20 answers). */
  searchPoints(text: string): Observable<Point[]> {
    return this.http.get<Point[]>(`${this.base}/points/search`, { params: new HttpParams().set('q', text) });
  }

  /** One point by code – for a link with a code (?code=); the API answers 404 when it does not exist. */
  point(code: string): Observable<Point> {
    return this.http.get<Point>(`${this.base}/points/${encodeURIComponent(code)}`);
  }

  /** Creates a parcel: 201 + the label. The same key with the same request (a retry) returns the first parcel. */
  createLabel(request: LabelRequest, idempotencyKey: string): Observable<LabelResponse> {
    return this.http.post<LabelResponse>(`${this.base}/labels`, request, { headers: { 'Idempotency-Key': idempotencyKey } });
  }

  /** The same label again, without a new parcel; only with its token (in a header: URLs end up in logs). */
  label(parcelNumber: string, token: string): Observable<LabelResponse> {
    return this.http.get<LabelResponse>(`${this.base}/labels/${encodeURIComponent(parcelNumber)}`, { headers: { 'Label-Token': token } });
  }
}
