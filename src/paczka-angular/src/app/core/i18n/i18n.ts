import { DOCUMENT, Injectable, Service, effect, inject, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { en } from './en';
import { pl } from './pl';

export type Lang = 'pl' | 'en';
export type TextKey = keyof typeof pl;

/** A text not translated yet – kept as key + values, so it follows a later change of language. */
export interface Message {
  key: TextKey;
  params?: Record<string, string | number>;
}

const TEXTS: Record<Lang, Record<TextKey, string>> = { pl, en };
const STORAGE_KEY = 'paczka.lang';

/**
 * Texts in Polish or English, switchable while the app runs.
 * `lang` is a signal and `t()` reads it, so every template that calls `t('…')` is redrawn when the language changes –
 * no pipe and no page reload needed.
 */
@Service()
export class I18n {
  private readonly document = inject(DOCUMENT);
  readonly lang = signal<Lang>(this.stored());

  constructor() {
    // <html lang> tells screen readers which language to speak
    effect(() => (this.document.documentElement.lang = this.lang()));
  }

  /** The text of a key; `{name}` is replaced by `params.name`. An arrow function, so a component can keep it as `t`. */
  readonly t = (key: TextKey, params: Record<string, string | number> = {}): string =>
    TEXTS[this.lang()][key].replace(/\{(\w+)\}/g, (whole, name: string) => (name in params ? String(params[name]) : whole));

  readonly message = (m: Message): string => this.t(m.key, m.params);

  /** 13.9 → "13,90 zł" / "13.90 PLN". */
  readonly money = (amount: number): string =>
    this.lang() === 'pl' ? `${amount.toFixed(2).replace('.', ',')} zł` : `${amount.toFixed(2)} PLN`;

  use(lang: Lang): void {
    this.lang.set(lang);
    try {
      localStorage.setItem(STORAGE_KEY, lang);
    } catch {
      // storage blocked: the choice lasts until the page is closed
    }
  }

  private stored(): Lang {
    try {
      return localStorage.getItem(STORAGE_KEY) === 'en' ? 'en' : 'pl';
    } catch {
      return 'pl';
    }
  }
}

/** Page titles: a route's `title` is a text key; translated again when the language changes. */
@Injectable()
export class TranslatedTitle extends TitleStrategy {
  private readonly i18n = inject(I18n);
  private readonly title = inject(Title);
  private readonly key = signal<TextKey | null>(null);

  constructor() {
    super();
    effect(() => {
      const key = this.key();
      this.title.setTitle(key ? `${this.i18n.t(key)} – Paczka` : 'Paczka');
    });
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.key.set((this.buildTitle(snapshot) as TextKey | undefined) ?? null);
  }
}
