import { Component, ElementRef, effect, inject, input, signal, viewChild } from '@angular/core';
import { I18n } from '../core/i18n/i18n';

/** False where the browser cannot show a PDF in a frame (Chrome on Android); undefined in old browsers = cannot either. */
export const canShowPdf = (): boolean => (navigator as { pdfViewerEnabled?: boolean }).pdfViewerEnabled === true;

/**
 * A PDF drawn onto canvases with pdf.js – for browsers without a PDF viewer of their own.
 * pdf.js (and its worker, copied next to the app by angular.json) is loaded only when this component is shown.
 */
@Component({
  selector: 'app-pdf-canvas',
  template: `
    <div #pages class="pdf-pages border rounded" role="img" [attr.aria-label]="title()"></div>
    @if (failed()) {
      <p class="text-muted mt-2" data-testid="preview-error">{{ t('label.previewError') }}</p>
    }
  `,
})
export class PdfCanvas {
  protected readonly t = inject(I18n).t;
  readonly pdf = input.required<Uint8Array>();
  readonly title = input.required<string>();
  protected readonly failed = signal(false);
  private readonly pages = viewChild.required<ElementRef<HTMLDivElement>>('pages');

  constructor() {
    // a new PDF → drawn again; a newer one wins over a slower older one
    let drawing = 0;
    effect(() => {
      const pdf = this.pdf();
      const id = ++drawing;
      this.draw(pdf, () => id === drawing).catch(() => this.failed.set(true));
    });
  }

  private async draw(pdf: Uint8Array, current: () => boolean): Promise<void> {
    this.failed.set(false);
    const pdfjs = await import('pdfjs-dist');
    pdfjs.GlobalWorkerOptions.workerSrc = 'pdf.worker.min.mjs';
    // a copy: pdf.js hands the bytes over to its worker, which empties the original
    const task = pdfjs.getDocument({ data: pdf.slice() });
    try {
      const document = await task.promise;
      const box = this.pages().nativeElement;
      const canvases: HTMLCanvasElement[] = [];
      for (let n = 1; n <= document.numPages; n++) {
        const page = await document.getPage(n);
        // as wide as the box, sharp on high-density screens
        const scale = (box.clientWidth / page.getViewport({ scale: 1 }).width) * (window.devicePixelRatio || 1);
        const viewport = page.getViewport({ scale });
        const canvas = window.document.createElement('canvas');
        canvas.width = Math.floor(viewport.width);
        canvas.height = Math.floor(viewport.height);
        await page.render({ canvas, viewport }).promise;
        canvases.push(canvas);
      }
      if (current()) box.replaceChildren(...canvases);
    } finally {
      await task.destroy();   // frees the worker
    }
  }
}
