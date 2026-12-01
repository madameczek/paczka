import { expect, test } from '@playwright/test';
import { CITY, anyPoint, cityPoints } from './test-points';

test.describe('Language switch', () => {
  test('PL → EN changes the page, the title and the map; kept after a reload; back to PL @mobile', async ({ page, request }) => {
    const count = (await cityPoints(request)).length;
    await page.goto(`/?city=${encodeURIComponent(CITY)}`);
    await expect(page).toHaveTitle('Punkty odbioru – Paczka');
    await expect(page.getByTestId('list-count')).toHaveText(`widoczne: ${count} z ${count}`);

    await page.getByRole('button', { name: 'EN – English' }).click();

    await expect(page).toHaveTitle('Pick-up points – Paczka');
    await expect(page.getByTestId('list-count')).toHaveText(`visible: ${count} of ${count}`);
    await expect(page.getByRole('button', { name: 'Zoom in' })).toBeVisible();
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');

    await page.reload();
    await expect(page.getByTestId('list-count')).toHaveText(`visible: ${count} of ${count}`);

    await page.getByRole('button', { name: 'PL – polski' }).click();
    await expect(page.getByTestId('list-count')).toHaveText(`widoczne: ${count} z ${count}`);
    await expect(page.getByRole('button', { name: 'Przybliż' })).toBeVisible();
  });

  test('what was typed and the errors shown stay, in the other language', async ({ page, request }) => {
    const { pointCode } = await anyPoint(request);
    await page.goto(`/labels/new?code=${pointCode}`);
    await page.getByLabel('Imię').first().fill('Anna');
    await page.getByRole('button', { name: 'Utwórz etykietę' }).click();
    await expect(page.locator('[id="sender.email-error"]')).toHaveText('Pole wymagane.');

    await page.getByRole('button', { name: 'EN – English' }).click();

    await expect(page.locator('[id="sender.email-error"]')).toHaveText('Required field.');
    await expect(page.getByLabel('First name').first()).toHaveValue('Anna');
  });

  test('no Polish text is left on the English pages', async ({ page, request }) => {
    const { pointCode } = await anyPoint(request);
    await page.addInitScript(() => localStorage.setItem('paczka.lang', 'en'));
    // pages without point data (addresses are Polish on purpose)
    for (const url of ['/', '/labels/new', '/labels/1', '/labels/1#x']) {
      await page.goto(url);
      await expect(page.locator('h1')).toBeVisible();
      await expect(page.locator('body')).not.toContainText(/[ąćęłńóśźż]/i);
    }
    await page.goto(`/labels/new?code=${pointCode}`);
    await page.getByRole('button', { name: 'Create label' }).click();
    await expect(page.locator('.invalid-feedback').first()).toBeVisible();
    for (const text of await page.locator('.invalid-feedback').allTextContents()) {
      expect(text).not.toMatch(/[ąćęłńóśźż]/i);
    }
  });
});
