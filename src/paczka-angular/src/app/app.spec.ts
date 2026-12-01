import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

describe('App', () => {
  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({ imports: [App], providers: [provideRouter([])] }).compileComponents();
  });

  it('shows the navigation in Polish and the API address', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const html = fixture.nativeElement as HTMLElement;

    expect(html.querySelector('nav')?.textContent).toContain('Punkty odbioru');
    expect(html.querySelector('nav')?.textContent).toContain('Nadaj paczkę');
    expect(html.querySelector('footer')?.textContent).toContain('/api/v1');
  });

  it('EN switches the texts; the pressed button is marked', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const html = fixture.nativeElement as HTMLElement;
    const [polish, english] = Array.from(html.querySelectorAll('button'));

    english.click();
    await fixture.whenStable();

    expect(html.querySelector('nav')?.textContent).toContain('Send a parcel');
    expect(english.getAttribute('aria-pressed')).toBe('true');
    expect(polish.getAttribute('aria-pressed')).toBe('false');
    localStorage.clear();
  });
});
