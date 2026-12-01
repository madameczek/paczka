import { Component, inject, input } from '@angular/core';
import { I18n, TextKey } from '../core/i18n/i18n';

/** "1. Details – 2. Summary – 3. Confirmation": shows where the user is; the pages do the moving. */
@Component({
  selector: 'app-stepper',
  template: `
    <ol class="stepper list-unstyled d-flex gap-2 mb-4" [attr.aria-label]="t('step.label')">
      @for (key of steps; track key; let i = $index) {
        <li class="flex-fill" [class.done]="i + 1 < step()" [class.current]="i + 1 === step()"
            [attr.aria-current]="i + 1 === step() ? 'step' : null">{{ i + 1 }}. {{ t(key) }}</li>
      }
    </ol>
  `,
  styles: `
    li { padding-top: .4rem; border-top: 4px solid #dee2e6; color: #595f64; font-size: .9rem; }
    li.done { border-color: var(--brand-line); }
    li.current { border-color: var(--brand-line); color: var(--brand-dark); font-weight: 600; }
  `,
})
export class Stepper {
  protected readonly t = inject(I18n).t;
  readonly step = input.required<1 | 2 | 3>();
  protected readonly steps: TextKey[] = ['step.details', 'step.summary', 'step.confirmation'];
}
