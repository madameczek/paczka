import { APIRequestContext, Page, expect } from '@playwright/test';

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

/** The form with the point already chosen. */
export async function openForm(page: Page, pointCode: string): Promise<void> {
  await page.goto(`/?code=${pointCode}`);
  await expect(page.getByTestId('selected-point')).toContainText(pointCode);
}

/** Step 1 with the development test data. */
export async function fillForm(page: Page, pointCode: string): Promise<void> {
  await openForm(page, pointCode);
  await page.getByRole('button', { name: 'Wypełnij danymi testowymi' }).click();
}

/** Step 2. */
export async function openSummary(page: Page, pointCode: string): Promise<void> {
  await fillForm(page, pointCode);
  await page.getByRole('button', { name: 'Dalej' }).click();
  await expect(page.getByRole('heading', { name: 'Podsumowanie' })).toBeFocused();
}
