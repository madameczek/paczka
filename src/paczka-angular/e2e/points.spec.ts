import { expect, test } from '@playwright/test';
import { CITY, cityPoints } from './test-points';

test.describe('Punkty odbioru', () => {
  let count: number;
  let all: string;

  test.beforeAll(async ({ request }) => {
    count = (await cityPoints(request)).length;
    all = `widoczne: ${count} z ${count}`;
  });

  test('city → map + list; row click opens the point on the map without shrinking the list @mobile', async ({ page }) => {
    await page.goto('/points');
    await page.getByLabel('Miejscowość').fill(CITY);
    await page.getByRole('button', { name: 'Pokaż punkty' }).click();

    await expect(page).toHaveURL(/city=Krak/);
    await expect(page.getByRole('heading', { name: `${CITY} – punkty: ${count}` })).toBeVisible();
    await expect(page.locator('.leaflet-container')).toBeVisible();
    await expect(page.getByTestId('list-count')).toHaveText(all);

    const row = page.locator('tbody tr').nth(1);
    const code = (await row.locator('button').first().textContent())!.trim();
    await row.locator('button').first().click();

    await expect(page.locator('.leaflet-popup')).toContainText(code);
    await expect(row).toHaveClass(/table-active/);
    await expect(page.getByTestId('list-count')).toHaveText(all); // our zoom ≠ user's move
  });

  test('the list follows the map when the user moves it; the checkbox turns that off', async ({ page }) => {
    await page.goto(`/points?city=${encodeURIComponent(CITY)}`);
    await expect(page.getByTestId('list-count')).toHaveText(all);

    // zoom in twice with the + button (a user action) → fewer points in view
    await page.locator('.leaflet-control-zoom-in').click();
    await page.locator('.leaflet-control-zoom-in').click();
    await expect(page.getByTestId('list-count')).not.toHaveText(all);

    await page.getByLabel('Tylko widoczne na mapie').uncheck();
    await expect(page.getByTestId('list-count')).toHaveText(all);
  });

  test('"Wybierz" in a map popup opens the form with that point', async ({ page }) => {
    await page.goto(`/points?city=${encodeURIComponent(CITY)}`);
    const code = (await page.locator('tbody tr').first().locator('button').first().textContent())!.trim();
    await page.locator('tbody tr').first().locator('button').first().click();
    await page.locator('.leaflet-popup').getByRole('button', { name: 'Wybierz' }).click();

    await expect(page).toHaveURL(new RegExp(`/\\?code=${code}`));
    await expect(page.getByTestId('selected-point')).toContainText(code);
  });
});
