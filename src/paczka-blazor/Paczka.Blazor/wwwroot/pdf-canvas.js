// A PDF drawn onto canvases with pdf.js, used by PdfCanvas.razor where the browser has no PDF viewer of its own.
// pdf.js and its worker are loaded with the first label drawn.
const drawing = new WeakMap(); // box → number of its latest drawing: a newer PDF wins over a slower older one

export async function draw(box, bytes) {
  const id = (drawing.get(box) ?? 0) + 1;
  drawing.set(box, id);
  const pdfjs = await import('./lib/pdf.min.mjs');
  pdfjs.GlobalWorkerOptions.workerSrc = 'lib/pdf.worker.min.mjs';
  const task = pdfjs.getDocument({ data: bytes });
  try {
    const document = await task.promise;
    const canvases = [];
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
    if (drawing.get(box) === id) box.replaceChildren(...canvases);
  } finally {
    await task.destroy(); // frees the worker
  }
}
