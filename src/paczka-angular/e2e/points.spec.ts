import { expect, test } from '@playwright/test';

// TODO (step 2): adjust to the imported points; written for a seed with 25 points in Kraków.
const CITY = 'Kraków';

test.describe('Punkty odbioru', () => {
  test('city → map + list; row click opens the point on the map without shrinking the list @mobile', async ({ page }) => {
    await page.goto('/');
    await page.getByLabel('Miejscowość').fill(CITY);
    await page.getByRole('button', { name: 'Pokaż punkty' }).click();

    await expect(page).toHaveURL(/city=Krak/);
    await expect(page.getByRole('heading', { name: `${CITY} – punkty: 25` })).toBeVisible();
    await expect(page.locator('.leaflet-container')).toBeVisible();
    await expect(page.getByTestId('list-count')).toHaveText('widoczne: 25 z 25');

    const row = page.locator('tbody tr').nth(1);
    const code = (await row.locator('button').textContent())!.trim();
    await row.locator('button').click();

    await expect(page.locator('.leaflet-popup')).toContainText(code);
    await expect(row).toHaveClass(/table-active/);
    await expect(page.getByTestId('list-count')).toHaveText('widoczne: 25 z 25'); // our zoom ≠ user's move
  });

  test('the list follows the map when the user moves it; the checkbox turns that off', async ({ page }) => {
    await page.goto(`/?city=${encodeURIComponent(CITY)}`);
    await expect(page.getByTestId('list-count')).toHaveText('widoczne: 25 z 25');

    // zoom in twice with the + button (a user action) → fewer points in view
    await page.locator('.leaflet-control-zoom-in').click();
    await page.locator('.leaflet-control-zoom-in').click();
    await expect(page.getByTestId('list-count')).not.toHaveText('widoczne: 25 z 25');

    await page.getByLabel('Tylko widoczne na mapie').uncheck();
    await expect(page.getByTestId('list-count')).toHaveText('widoczne: 25 z 25');
  });

  test('"Wybierz" in a map popup opens the form with that point', async ({ page }) => {
    await page.goto(`/?city=${encodeURIComponent(CITY)}`);
    const code = (await page.locator('tbody tr').first().locator('button').textContent())!.trim();
    await page.locator('tbody tr').first().locator('button').click();
    await page.locator('.leaflet-popup').getByRole('button', { name: 'Wybierz' }).click();

    await expect(page).toHaveURL(new RegExp(`/labels/new\\?code=${code}`));
    await expect(page.getByTestId('selected-point')).toContainText(code);
  });
});
