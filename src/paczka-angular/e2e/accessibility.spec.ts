import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';

// Angular's rules (CLAUDE.md): pass all AXE checks, WCAG AA. Run on every page, on desktop and phone size.
const pages = [
  { name: 'points', url: '/?city=Krak%C3%B3w', ready: 'widoczne:' },
  { name: 'form', url: '/labels/new?code=KK-219860-R1-47', ready: 'KWIATOWA 101' },
  { name: 'label not found', url: '/labels/1', ready: 'Nie ma paczki' },
];

for (const p of pages) {
  test(`no AXE violations (WCAG 2.1 AA): ${p.name} @mobile`, async ({ page }) => {
    await page.goto(p.url);
    await expect(page.getByText(p.ready).first()).toBeVisible();

    const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'best-practice']).analyze();

    expect(result.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`)).toEqual([]);
  });
}

test('form with errors: still no AXE violations', async ({ page }) => {
  await page.goto('/labels/new?code=KK-219860-R1-47');
  await expect(page.getByText('KWIATOWA 101')).toBeVisible();
  await page.getByRole('button', { name: 'Utwórz etykietę' }).click();
  await expect(page.locator('.is-invalid').first()).toBeVisible();

  const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'best-practice']).analyze();
  expect(result.violations.map((v) => v.id)).toEqual([]);
});

test('no horizontal scrolling on a phone @mobile', async ({ page }) => {
  for (const p of pages) {
    await page.goto(p.url);
    await expect(page.getByText(p.ready).first()).toBeVisible();
    const tooWide = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
    expect(tooWide, p.name).toBe(false);
  }
});
