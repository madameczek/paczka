import { expect, test } from '@playwright/test';
import { anyPoint } from './test-points';

test.describe('Nadaj paczkę', () => {
  let pointCode: string;

  test.beforeAll(async ({ request }) => {
    pointCode = (await anyPoint(request)).pointCode;
  });

  test('empty form: nothing is sent, focus goes to the first wrong field with its message', async ({ page }) => {
    let posted = false;
    page.on('request', (r) => { if (r.method() === 'POST' && r.url().endsWith('/labels')) posted = true; });
    await page.goto(`/labels/new?code=${pointCode}`);
    await expect(page.getByTestId('selected-point')).toContainText(pointCode);

    await page.getByRole('button', { name: 'Utwórz etykietę' }).click();

    const first = page.locator('#sender\\.firstName');
    await expect(first).toBeFocused();
    await expect(first).toHaveAttribute('aria-describedby', 'sender.firstName-error');
    await expect(page.locator('[id="sender.firstName-error"]')).toHaveText('Wymagane imię i nazwisko lub nazwa firmy.');
    expect(posted).toBe(false);
  });

  test('COD without a transfer description is stopped in the browser', async ({ page }) => {
    await page.goto(`/labels/new?code=${pointCode}`);
    await page.getByRole('button', { name: 'Wypełnij danymi testowymi' }).click();
    await page.getByLabel('Pobranie (zł)').fill('45,50');
    await page.getByRole('button', { name: 'Utwórz etykietę' }).click();

    await expect(page.getByLabel('Tytuł przelewu')).toBeFocused();
    await expect(page.getByText('Przy pobraniu wymagany jest tytuł przelewu.')).toBeVisible();
  });

  test('a 422 from the server is shown on its field (API answer faked – nothing saved)', async ({ page }) => {
    await page.route('**/api/v1/labels', (route) =>
      route.fulfill({
        status: 422,
        contentType: 'application/problem+json',
        body: JSON.stringify({ status: 422, code: 'POINT_NOT_FOUND' }),
      }),
    );
    await page.goto(`/labels/new?code=${pointCode}`);
    await page.getByRole('button', { name: 'Wypełnij danymi testowymi' }).click();
    await page.getByRole('button', { name: 'Utwórz etykietę' }).click();

    await expect(page.getByLabel('Kod punktu *')).toBeFocused();
    await expect(page.getByText('Nieznany punkt odbioru.')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Utwórz etykietę' })).toBeEnabled();
  });

  // Creates one real parcel in the connected database per run.
  test('full flow: form → 201 → label with PDF; reload shows the same parcel', async ({ page }) => {
    await page.goto(`/labels/new?code=${pointCode}`);
    await page.getByRole('button', { name: 'Wypełnij danymi testowymi' }).click();
    await page.getByLabel('Pobranie (zł)').fill('12,34');
    await page.getByLabel('Tytuł przelewu').fill('E2E Angular');

    const created = page.waitForResponse((r) => r.request().method() === 'POST' && r.url().endsWith('/api/v1/labels'));
    await page.getByRole('button', { name: 'Utwórz etykietę' }).click();
    expect((await created).status()).toBe(201);

    await expect(page.getByRole('heading', { name: 'Etykieta paczki' })).toBeVisible();
    const parcel = (await page.getByTestId('parcel-number').textContent())!.trim();
    expect(parcel).toMatch(/^PA\d{11}$/);
    await expect(page).toHaveURL(new RegExp(`/labels/${parcel}#[\\w-]{22}$`));
    await expect(page.locator('iframe[title="Etykieta PDF"]')).toBeVisible();
    await expect(page.getByRole('link', { name: 'Pobierz PDF' })).toHaveAttribute('download', `etykieta-${parcel}.pdf`);

    // reload: the browser keeps the navigation state, so the label is shown again – and nothing is POSTed (E11)
    let postedAgain = false;
    page.on('request', (r) => { if (r.method() === 'POST') postedAgain = true; });
    await page.reload();
    await expect(page.getByTestId('parcel-number')).toHaveText(parcel);
    expect(postedAgain).toBe(false);

    // the link opened fresh (new tab, shared link): fetched with GET /labels/{n}
    const fresh = await page.context().newPage();
    const fetched = fresh.waitForResponse((r) => r.url().endsWith(`/api/v1/labels/${parcel}`));
    await fresh.goto(page.url());
    expect((await fetched).status()).toBe(200);
    await expect(fresh.getByTestId('parcel-number')).toHaveText(parcel);

    // the number alone, or with a wrong token, opens nothing
    const other = await page.context().newPage();
    await other.goto(`/labels/${parcel}`);
    await expect(other.getByText('Link do etykiety jest niepełny.')).toBeVisible();
    await other.goto('about:blank');
    await other.goto(`/labels/${parcel}#${'A'.repeat(22)}`);
    await expect(other.getByText(`Nie ma paczki o numerze ${parcel}.`)).toBeVisible();
  });

  test('the answer is lost after the server saved: the retry gets the same parcel, not a second one', async ({ page }) => {
    const numbers: string[] = [];
    await page.route('**/api/v1/labels', async (route) => {
      if (route.request().method() !== 'POST') return route.continue();
      const response = await route.fetch();
      numbers.push((await response.json()).parcelNumber);
      return numbers.length === 1 ? route.abort() : route.fulfill({ response });
    });
    await page.goto(`/labels/new?code=${pointCode}`);
    await expect(page.getByTestId('selected-point')).toContainText(pointCode);
    await page.getByRole('button', { name: 'Wypełnij danymi testowymi' }).click();
    await page.getByRole('button', { name: 'Utwórz etykietę' }).click();
    await expect(page.getByTestId('form-error')).toBeVisible();

    await page.getByRole('button', { name: 'Utwórz etykietę' }).click();

    await expect(page.getByTestId('parcel-number')).toHaveText(numbers[0]);
    expect(numbers).toEqual([numbers[0], numbers[0]]);
  });

  test('unknown parcel number → "not found" message', async ({ page }) => {
    await page.goto('/labels/1#x');
    await expect(page.getByText('Nie ma paczki o numerze 1.')).toBeVisible();
  });
});
