// "Accept" opens one popup for every request; the server gets only the request id and the PIN
(() => {
  const dialog = document.getElementById('acceptRequestDialog');
  const form = dialog.querySelector('form');
  const pin = document.getElementById('requestPin');
  document.querySelectorAll('[data-accept]').forEach(button => button.addEventListener('click', () => {
    form.elements.requestId.value = button.dataset.accept;
    document.getElementById('acceptRequestSummary').textContent = button.dataset.summary;
    dialog.showModal();
    pin.focus();
  }));
  dialog.querySelector('.close-dialog').addEventListener('click', () => dialog.close());
  dialog.addEventListener('close', () => {
    pin.value = '';
    pin.dispatchEvent(new Event('input'));   // pin-input.js empties the boxes
  });
  // one click only; the server also refuses a second answer
  document.querySelectorAll('main form, #acceptRequestDialog form').forEach(item => item.addEventListener('submit', () => {
    item.querySelector('[type="submit"]').disabled = true;
  }));
})();
