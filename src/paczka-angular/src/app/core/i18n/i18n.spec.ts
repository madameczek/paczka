import { TestBed } from '@angular/core/testing';
import { en } from './en';
import { I18n, TextKey } from './i18n';
import { pl } from './pl';

describe('I18n', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());

  it('Polish by default; the switch changes texts, money and <html lang>', () => {
    const i18n = TestBed.inject(I18n);
    expect(i18n.t('nav.form')).toBe('Nadaj paczkę');
    expect(i18n.money(13.9)).toBe('13,90 zł');

    i18n.use('en');
    TestBed.tick();

    expect(i18n.t('nav.form')).toBe('Send a parcel');
    expect(i18n.money(13.9)).toBe('13.90 PLN');
    expect(document.documentElement.lang).toBe('en');
  });

  it('remembers the choice', () => {
    TestBed.inject(I18n).use('en');
    TestBed.resetTestingModule();

    expect(TestBed.inject(I18n).lang()).toBe('en');
  });

  it('an unknown stored value falls back to Polish', () => {
    localStorage.setItem('paczka.lang', 'xx');

    expect(TestBed.inject(I18n).lang()).toBe('pl');
  });

  it('fills in values; a value with braces is not filled in again', () => {
    const i18n = TestBed.inject(I18n);

    expect(i18n.t('points.count', { city: 'Kraków', count: 75 })).toBe('Kraków – punkty: 75');
    expect(i18n.t('error.raw', { text: '{max}' })).toBe('{max}');
  });

  it('both languages use the same placeholders', () => {
    const names = (s: string) => [...s.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort();

    for (const key of Object.keys(pl) as TextKey[]) {
      expect(names(en[key]), key).toEqual(names(pl[key]));
    }
  });
});
