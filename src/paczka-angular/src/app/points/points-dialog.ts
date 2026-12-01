import { Component, ElementRef, afterNextRender, inject, output, signal, viewChild } from '@angular/core';
import { I18n } from '../core/i18n/i18n';
import { Point } from '../core/models';
import { PointsBrowser } from './points-browser';

/**
 * "Choose on the map" pop-up. A native <dialog> opened with showModal(): the browser itself keeps the focus inside,
 * closes it on Esc and gives the focus back afterwards. The parent shows it with `@if` and removes it on `closed`.
 */
@Component({
  selector: 'app-points-dialog',
  imports: [PointsBrowser],
  template: `
    <dialog #dialog class="points-dialog border-0 rounded p-3" aria-labelledby="points-dialog-title" (close)="closed.emit()">
      <div class="d-flex justify-content-between align-items-center mb-3">
        <h2 class="h5 mb-0" id="points-dialog-title">{{ t('form.chooseOnMap') }}</h2>
        <button type="button" class="btn-close" [attr.aria-label]="t('dialog.close')" (click)="dialog.close()"></button>
      </div>
      <app-points-browser [(city)]="city" (selected)="choose($event)" />
    </dialog>
  `,
  styles: `
    .points-dialog { width: min(960px, calc(100vw - 1rem)); max-width: none; max-height: calc(100dvh - 1rem); overflow-y: auto; }
    .points-dialog::backdrop { background: rgba(0, 0, 0, .5); }
  `,
})
export class PointsDialog {
  protected readonly t = inject(I18n).t;
  readonly selected = output<Point>();
  readonly closed = output<void>();
  protected readonly city = signal('');
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    afterNextRender(() => this.dialog().nativeElement.showModal());
  }

  protected choose(point: Point): void {
    this.selected.emit(point);
    this.dialog().nativeElement.close();
  }
}
