import { Component, inject } from '@angular/core';
import { IsActiveMatchOptions, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { environment } from '../environments/environment';
import { I18n, Lang } from './core/i18n/i18n';

/** The shell: header with navigation, the current page (<router-outlet>), footer. */
@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
})
export class App {
  readonly api = environment.apiBaseUrl;
  readonly i18n = inject(I18n);
  protected readonly t = this.i18n.t;
  /** The form is the active page at "/" with any query (?code=, ?step=). */
  readonly home: IsActiveMatchOptions = { paths: 'exact', queryParams: 'ignored', fragment: 'ignored', matrixParams: 'ignored' };
  readonly languages: { lang: Lang; name: string }[] = [
    { lang: 'pl', name: 'polski' },
    { lang: 'en', name: 'English' },
  ];
}
