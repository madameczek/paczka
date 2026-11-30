import { APIRequestContext, expect } from '@playwright/test';

// The points live only in the database, so the tests ask the API for them – no real point is written in the repo.
const API = 'http://localhost:5080/api/v1';

export const CITY = 'Kraków';

export interface TestPoint {
  pointCode: string;
  city: string;
}

/** All points of the test city, as the API returns them. */
export async function cityPoints(request: APIRequestContext): Promise<TestPoint[]> {
  const response = await request.get(`${API}/points`, { params: { city: CITY } });
  expect(response.status(), 'GET points').toBe(200);
  const points: TestPoint[] = await response.json();
  expect(points.length, `points in ${CITY} – import the points first`).toBeGreaterThan(1);
  return points;
}

/** A point that exists in the database. */
export async function anyPoint(request: APIRequestContext): Promise<TestPoint> {
  return (await cityPoints(request))[0];
}
