// ATMs and Subscription companies: a button opens a popup and fills its form; the form posts to the server.
// One listener on the page, so the buttons also work inside the "Show more" popup.
document.addEventListener('click', event => {
  if (event.target.closest('[data-close-dialog]')) { event.target.closest('dialog').close(); return; }
  const button = event.target.closest('[data-open-dialog]');
  if (!button) return;
  const dialog = document.getElementById(button.dataset.openDialog);
  const form = dialog.querySelector('form');
  form.reset();
  Object.entries(JSON.parse(button.dataset.values)).forEach(([name, value]) => {
    const field = form.elements[name];
    if (field.type === 'checkbox') field.checked = value;
    else field.value = value ?? '';
  });
  dialog.querySelector('[data-title]').textContent = button.dataset.title;
  dialog.querySelectorAll('[data-new-only]').forEach(part => {
    part.hidden = !('isNew' in button.dataset);
    part.querySelector('input').disabled = part.hidden;
  });
  dialog.showModal();
});
