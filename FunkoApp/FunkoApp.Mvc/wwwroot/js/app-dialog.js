// ============================================================================
// app-dialog.js - el diálogo de confirmación y los avisos de la tienda.
// Vive en un fichero y no en un <script> en línea: la cabecera
// Content-Security-Policy "default-src 'self'" (punto 15.6) solo permite cargar
// recursos del propio origen y un script en línea quedaría bloqueado. Los textos
// localizados viajan en data-confirm-text y data-close-text del propio diálogo.
// ============================================================================
(() => {
  const dialog = document.getElementById('app-dialog');
  const message = document.getElementById('app-dialog-message');
  const cancel = document.getElementById('app-dialog-cancel');
  const ok = document.getElementById('app-dialog-ok');
  let pendingForm = null;
  let pendingSubmitter = null;

  const close = () => {
    if (dialog.open) dialog.close();
    pendingForm = null;
    pendingSubmitter = null;
  };

  cancel.addEventListener('click', close);
  ok.addEventListener('click', () => {
    const form = pendingForm;
    const submitter = pendingSubmitter;
    close();
    if (!form) return;

    // requestSubmit conserva el botón pulsado (formaction, formmethod y name/value).
    form.dataset.confirmed = 'true';
    if (submitter && submitter.form === form) form.requestSubmit(submitter);
    else form.requestSubmit();
    delete form.dataset.confirmed;
  });

  document.addEventListener('submit', event => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || form.dataset.confirmed === 'true') return;

    const submitter = event.submitter;
    const confirmation = submitter?.dataset.confirm || form.dataset.confirm;
    if (!confirmation) return;

    event.preventDefault();
    pendingForm = form;
    pendingSubmitter = submitter;
    message.textContent = confirmation;
    cancel.hidden = false;
    ok.textContent = dialog.dataset.confirmText;
    dialog.showModal();
  });

  const initialMessage = dialog.dataset.message;
  if (initialMessage) {
    message.textContent = initialMessage;
    cancel.hidden = true;
    ok.textContent = dialog.dataset.closeText;
    dialog.showModal();
  }
})();
