// The few things .NET cannot do without the DOM. Called through IJSRuntime as paczka.*
window.paczka = {
  load(key) {
    try { return localStorage.getItem(key); } catch { return null; }
  },
  save(key, value) {
    try { localStorage.setItem(key, value); } catch { /* storage blocked: the choice lasts until the page is closed */ }
  },
  setLang(lang) {
    document.documentElement.lang = lang;
  },

  /** A dialog opened modally: the browser keeps the focus inside, closes it on Esc and gives the focus back. */
  showModal(dialog, dotnet) {
    dialog.addEventListener('close', () => dotnet.invokeMethodAsync('OnClosed'));
    dialog.showModal();
  },
  closeDialog(dialog) {
    dialog.close();
  },

  /** Enter must not submit the form and the arrows must not move the caret; .NET handlers run too late to prevent that. */
  initCombobox(input) {
    input.addEventListener('keydown', (e) => {
      if (['Enter', 'ArrowDown', 'ArrowUp'].includes(e.key)) e.preventDefault();
    });
  },
  scrollToOption(id) {
    document.getElementById(id)?.scrollIntoView({ block: 'nearest' });
  },

  focusStep(step) {
    document.querySelector(`[data-step-heading="${step}"]`)?.focus();
    window.scrollTo({ top: 0 });
  },
  /** Keyboard / screen-reader users land on the first wrong field, or on the message at the top. */
  focusFirstError() {
    const target = document.querySelector('[data-testid="form-error"], .is-invalid');
    target?.closest('details')?.setAttribute('open', ''); // a field in a closed section cannot get the focus
    target?.focus();
    target?.scrollIntoView({ block: 'center' });
  },

  /** False in Chrome on Android; old browsers without the property cannot show PDFs in a frame either. */
  canShowPdf() {
    return navigator.pdfViewerEnabled === true;
  },
  createPdfUrl(bytes) {
    return URL.createObjectURL(new Blob([bytes], { type: 'application/pdf' }));
  },
  revokeUrl(url) {
    URL.revokeObjectURL(url);
  },
};
