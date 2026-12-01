import AxeBuilder from '@axe-core/playwright';
import { Page, expect, test } from '@playwright/test';
import { CITY, anyPoint, openSummary } from './test-points';

// Angular's rules (CLAUDE.md): pass all AXE checks, WCAG AA. Run on every page, on desktop and phone size.
const pages = [
  { name: 'points', url: () => `/points?city=${encodeURIComponent(CITY)}`, ready: (page: Page) => page.getByTestId('list-count') },
  { name: 'form', url: (code: string) => `/?code=${code}`, ready: (page: Page) => page.getByTestId('selected-point') },
  { name: 'label not found', url: () => '/labels/1#x', ready: (page: Page) => page.getByText('Nie ma paczki') },
];

let pointCode: string;

test.beforeAll(async ({ request }) => {
  pointCode = (await anyPoint(request)).pointCode;
});

for (const p of pages) {
  test(`no AXE violations (WCAG 2.1 AA): ${p.name} @mobile`, async ({ page }) => {
    await page.goto(p.url(pointCode));
    await expect(p.ready(page)).toBeVisible();

    const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'best-practice']).analyze();

    expect(result.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`)).toEqual([]);
  });
}

for (const p of pages) {
  test(`English, no AXE violations: ${p.name}`, async ({ page }) => {
    await page.addInitScript(() => localStorage.setItem('paczka.lang', 'en'));
    await page.goto(p.url(pointCode));
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');
    await expect(p.name === 'label not found' ? page.getByText('There is no parcel') : p.ready(page)).toBeVisible();

    const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'best-practice']).analyze();

    expect(result.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`)).toEqual([]);
  });
}

test('form with errors: still no AXE violations', async ({ page }) => {
  await page.goto(`/?code=${pointCode}`);
  await expect(page.getByTestId('selected-point')).toContainText(pointCode);
  await page.getByRole('button', { name: 'Dalej' }).click();
  await expect(page.locator('.is-invalid').first()).toBeVisible();

  const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'best-practice']).analyze();
  expect(result.violations.map((v) => v.id)).toEqual([]);
});

test('summary, open suggestions and the map pop-up: no AXE violations, no horizontal scrolling @mobile', async ({ page }) => {
  const check = async () => {
    const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'best-practice']).analyze();
    expect(result.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`)).toEqual([]);
    expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false);
  };
  await openSummary(page, pointCode);
  await check();

  await page.goto('/');
  await page.locator('#pointCode').pressSequentially('krakow');
  await page.locator('#pointCode').press('ArrowDown');
  await expect(page.getByRole('option').first()).toBeVisible();
  await check();

  await page.keyboard.press('Escape');
  await page.getByRole('button', { name: 'Wybierz na mapie' }).click();
  await page.getByRole('dialog').getByLabel('Miejscowość').fill(CITY);
  await page.getByRole('dialog').getByRole('button', { name: 'Pokaż punkty' }).click();
  await expect(page.getByTestId('list-count')).toBeVisible();
  await check();
});

test('no horizontal scrolling on a phone @mobile', async ({ page }) => {
  for (const p of pages) {
    await page.goto(p.url(pointCode));
    await expect(p.ready(page)).toBeVisible();
    const tooWide = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
    expect(tooWide, p.name).toBe(false);
  }
});
