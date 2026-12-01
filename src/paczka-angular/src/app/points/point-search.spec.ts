import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { Point } from '../core/models';
import { PointSearch } from './point-search';

describe('PointSearch', () => {
  const points = ['A-1', 'A-2'].map((pointCode) => ({ pointCode, city: 'Testowo' }) as Point);
  let http: HttpTestingController;

  async function create() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(PointSearch);
    fixture.componentRef.setInput('inputId', 'p');
    await fixture.whenStable();
    const html = fixture.nativeElement as HTMLElement;
    const input = html.querySelector('input')!;
    const type = async (text: string) => {
      input.value = text;
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();
      await new Promise((r) => setTimeout(r, 300)); // longer than the pause in typing
      await fixture.whenStable();
    };
    const answer = async (text: string, result: Point[] = points) => {
      http.expectOne((r) => r.url === `${environment.apiBaseUrl}/points/search` && r.params.get('q') === text).flush(result);
      await fixture.whenStable();
    };
    const key = async (name: string) => {
      const event = new KeyboardEvent('keydown', { key: name, cancelable: true });
      input.dispatchEvent(event);
      await fixture.whenStable();
      return event;
    };
    const chosen: string[] = [];
    fixture.componentInstance.selected.subscribe((p) => chosen.push(p.pointCode));
    return { html, input, type, answer, key, chosen, status: () => html.querySelector('[role="status"]')!.textContent };
  }

  afterEach(() => http.verify());

  it('fewer than 3 characters: no call, a hint', async () => {
    const s = await create();
    await s.type(' te ');
    expect(s.status()).toBe('Wpisz co najmniej 3 znaki.');
  });

  it('3 characters: suggestions; ↓ ↓ Enter chooses the second and empties the field', async () => {
    const s = await create();
    await s.type('tes');
    await s.answer('tes');
    expect(s.input.getAttribute('aria-expanded')).toBe('true');
    expect(s.status()).toBe('Znalezione punkty: 2');

    await s.key('ArrowDown');
    await s.key('ArrowDown');
    expect(s.input.getAttribute('aria-activedescendant')).toBe('p-list-1');
    await s.key('Enter');

    expect(s.chosen).toEqual(['A-2']);
    expect(s.input.value).toBe('');
    expect(s.input.getAttribute('aria-expanded')).toBe('false');
  });

  it('Enter never submits the form around it', async () => {
    const s = await create();
    expect((await s.key('Enter')).defaultPrevented).toBe(true);
    expect(s.chosen).toEqual([]);
  });

  it('the same point can be chosen again after the same search', async () => {
    const s = await create();
    for (let i = 0; i < 2; i++) {
      await s.type('tes');
      await s.answer('tes');
      await s.key('ArrowDown');
      await s.key('Enter');
      await s.type('');
    }
    expect(s.chosen).toEqual(['A-1', 'A-1']);
  });

  it('nothing found / error: said in words', async () => {
    const s = await create();
    await s.type('xyz');
    await s.answer('xyz', []);
    expect(s.status()).toBe('Nie znaleziono punktu.');

    await s.type('xyzz');
    http.expectOne((r) => r.params.get('q') === 'xyzz').error(new ProgressEvent('error'));
    await new Promise((r) => setTimeout(r));
    expect(s.status()).toBe('Wyszukiwanie jest teraz niedostępne. Spróbuj ponownie.');
  });
});
