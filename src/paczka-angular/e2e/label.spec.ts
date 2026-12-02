import { expect, test } from '@playwright/test';
import { CITY, anyPoint, fillForm, openForm, openSummary, pointWithCod } from './test-points';

test.describe('Nadaj paczkę', () => {
  let pointCode: string;

  test.beforeAll(async ({ request }) => {
    pointCode = (await anyPoint(request)).pointCode;
  });

  test('empty form: nothing is sent, focus goes to the first wrong field with its message', async ({ page }) => {
    let posted = false;
    page.on('request', (r) => { if (r.method() === 'POST' && r.url().endsWith('/labels')) posted = true; });
    await openForm(page, pointCode);

    await page.getByRole('button', { name: 'Dalej' }).click();

    const first = page.locator('#recipient\\.firstName');
    await expect(first).toBeFocused();
    await expect(first).toHaveAttribute('aria-describedby', 'recipient.firstName-error');
    await expect(page.locator('[id="recipient.firstName-error"]')).toHaveText('Wymagane imię i nazwisko lub nazwa firmy.');
    expect(posted).toBe(false);
  });

  test('COD at a point that does not offer it is stopped in the browser', async ({ page, request }) => {
    await fillForm(page, (await pointWithCod(request, false)).pointCode);
    await expect(page.getByTestId('point-cod')).toHaveText('Bez pobrania');
    await page.getByLabel('Pobranie (zł)').fill('45,50');
    await page.getByLabel('Tytuł przelewu').fill('T');
    await page.getByRole('button', { name: 'Dalej' }).click();

    await expect(page.getByLabel('Pobranie (zł)')).toBeFocused();
    await expect(page.getByText('Ten punkt nie obsługuje pobrania.')).toBeVisible();
  });

  test('COD without a transfer description is stopped in the browser', async ({ page, request }) => {
    await fillForm(page, (await pointWithCod(request, true)).pointCode);
    await page.getByLabel('Pobranie (zł)').fill('45,50');
    await page.getByRole('button', { name: 'Dalej' }).click();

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
    await openSummary(page, pointCode);
    await page.getByRole('button', { name: 'Wyślij i utwórz etykietę' }).click();

    await expect(page.locator('#pointCode')).toBeFocused();
    await expect(page.getByText('Nieznany punkt odbioru.')).toBeVisible();
    await expect(page.locator('#sender\\.email')).toHaveValue('nadawca.test@example.com');
  });

  test('a 422 about a text field is shown on it and gone once the field changes (API answer faked)', async ({ page }) => {
    await page.route('**/api/v1/labels', (route) =>
      route.fulfill({
        status: 422,
        contentType: 'application/problem+json',
        body: JSON.stringify({ status: 422, code: 'SENDER_EMAIL_REQUIRED' }),
      }),
    );
    await openSummary(page, pointCode);
    await page.getByRole('button', { name: 'Wyślij i utwórz etykietę' }).click();

    const email = page.locator('#sender\\.email');
    const error = page.locator('[id="sender.email-error"]');
    await expect(email).toBeFocused();
    await expect(error).toHaveText('Wymagany e-mail nadawcy.');

    await email.fill('inny@example.com');
    await expect(error).toHaveCount(0);
  });

  test('the browser\'s Back goes from the summary to the form with everything still typed @mobile', async ({ page }) => {
    await openSummary(page, pointCode);
    await page.goBack();

    await expect(page.locator('#sender\\.email')).toHaveValue('nadawca.test@example.com');
    await expect(page.getByTestId('selected-point')).toContainText(pointCode);
    await expect(page.locator('[aria-current="step"]')).toHaveText('1. Dane');
  });

  test('size card → price; search by town without Polish letters, chosen with the keyboard @mobile', async ({ page }) => {
    await page.goto('/');
    await page.getByRole('radio', { name: /^L/ }).check();
    await expect(page.getByTestId('total')).toHaveText('16,90 zł');

    const search = page.locator('#pointCode');
    await search.pressSequentially('krakow');
    await expect(page.getByRole('option').first()).toContainText(CITY);
    await search.press('ArrowDown');
    await search.press('Enter');

    await expect(page.getByTestId('selected-point')).toContainText(CITY);
    await expect(page.getByRole('option')).toHaveCount(0);
  });

  test('search: a suggestion chosen with the mouse', async ({ page }) => {
    await page.goto('/');
    await page.locator('#pointCode').pressSequentially(pointCode.toLowerCase());
    await page.getByRole('option').first().click();
    await expect(page.getByTestId('selected-point')).toContainText(pointCode);
  });

  test('point chosen in the map pop-up; Esc closes it and the focus returns @mobile', async ({ page }) => {
    await page.goto('/');
    const open = page.getByRole('button', { name: 'Wybierz na mapie' });
    await open.click();
    const dialog = page.getByRole('dialog', { name: 'Wybierz na mapie' });
    await dialog.getByLabel('Miejscowość').fill(CITY);
    await dialog.getByRole('button', { name: 'Pokaż punkty' }).click();
    await expect(dialog.locator('.leaflet-marker-icon').first()).toBeVisible();

    await page.keyboard.press('Escape');
    await expect(dialog).toHaveCount(0);
    await expect(open).toBeFocused();

    await open.click();
    await dialog.getByLabel('Miejscowość').fill(CITY);
    await dialog.getByRole('button', { name: 'Pokaż punkty' }).click();
    const row = dialog.locator('tbody tr').first();
    const code = (await row.locator('button').first().textContent())!.trim();
    await row.getByRole('button', { name: `Wybierz ${code}` }).click();

    await expect(dialog).toHaveCount(0);
    await expect(page.getByTestId('selected-point')).toContainText(code);
  });

  test('an error in the closed address section opens it', async ({ page }) => {
    await fillForm(page, pointCode);
    const postCode = page.locator('#recipient\\.postCode');
    await page.getByText('Adres odbiorcy (opcjonalny)').click();
    await postCode.fill('123');
    await page.getByText('Adres odbiorcy (opcjonalny)').click();
    await expect(postCode).toBeHidden();

    await page.getByRole('button', { name: 'Dalej' }).click();

    await expect(postCode).toBeFocused();
  });

  // Creates one real parcel in the connected database per run.
  test('full flow: form → summary → 201 → label with PDF; reload shows the same parcel', async ({ page, request }) => {
    await page.addInitScript(() => Object.defineProperty(navigator, 'pdfViewerEnabled', { get: () => true }));
    await fillForm(page, (await pointWithCod(request, true)).pointCode);
    await expect(page.getByTestId('point-cod')).toHaveText('Pobranie dostępne');
    await page.getByLabel('Pobranie (zł)').fill('12,34');
    await page.getByLabel('Tytuł przelewu').fill('E2E Angular');
    await page.getByRole('button', { name: 'Dalej' }).click();
    await expect(page.getByText('Pobranie: 12,34 zł')).toBeVisible();

    const created = page.waitForResponse((r) => r.request().method() === 'POST' && r.url().endsWith('/api/v1/labels'));
    await page.getByRole('button', { name: 'Wyślij i utwórz etykietę' }).click();
    expect((await created).status()).toBe(201);

    await expect(page.getByRole('heading', { name: 'Etykieta paczki' })).toBeVisible();
    await expect(page.locator('[aria-current="step"]')).toHaveText('3. Potwierdzenie');
    const parcel = (await page.getByTestId('parcel-number').textContent())!.trim();
    expect(parcel).toMatch(/^PA\d{11}$/);
    await expect(page).toHaveURL(new RegExp(`/labels/${parcel}#[\\w-]{22}$`));
    await expect(page.locator('iframe[title="Etykieta PDF"]')).toBeVisible();
    await expect(page.getByRole('link', { name: 'Pobierz PDF' })).toHaveAttribute('download', `etykieta-${parcel}.pdf`);

    // reload: the browser keeps the navigation state, so the label is shown again – and nothing is POSTed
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
    await expect(fresh.locator('[aria-current="step"]')).toHaveCount(0);

    // a browser without a PDF viewer (Chrome on Android): the label is drawn by pdf.js
    const phone = await page.context().newPage();
    await phone.addInitScript(() => Object.defineProperty(navigator, 'pdfViewerEnabled', { get: () => false }));
    await phone.goto(page.url());
    const canvas = phone.getByRole('img', { name: 'Etykieta PDF' }).locator('canvas');
    await expect(canvas).toHaveCount(1);
    await expect(phone.locator('iframe')).toHaveCount(0);
    // drawn, not blank: some pixels are dark (text, barcode)
    const dark = await canvas.evaluate((c: HTMLCanvasElement) => {
      const data = c.getContext('2d')!.getImageData(0, 0, c.width, c.height).data;
      let count = 0;
      for (let i = 0; i < data.length; i += 4) if (data[i] < 100 && data[i + 3] > 0) count++;
      return count;
    });
    expect(dark).toBeGreaterThan(1000);
    await expect(phone.getByRole('link', { name: 'Pobierz PDF' })).toHaveAttribute('download', `etykieta-${parcel}.pdf`);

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
    await openSummary(page, pointCode);
    await page.getByRole('button', { name: 'Wyślij i utwórz etykietę' }).click();
    await expect(page.getByTestId('form-error')).toBeVisible();

    await page.getByRole('button', { name: 'Wyślij i utwórz etykietę' }).click();

    await expect(page.getByTestId('parcel-number')).toHaveText(numbers[0]);
    expect(numbers).toEqual([numbers[0], numbers[0]]);
  });

  test('unknown parcel number → "not found" message', async ({ page }) => {
    await page.goto('/labels/1#x');
    await expect(page.getByText('Nie ma paczki o numerze 1.')).toBeVisible();
  });
});
