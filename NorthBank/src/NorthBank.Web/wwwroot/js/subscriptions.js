// every form on this page asks first; "confirm" in the popup really sends it
(() => {
  const dialog = document.getElementById('subscriptionDialog');
  let form;
  document.querySelectorAll('form[data-confirm]').forEach(item => item.addEventListener('submit', event => {
    event.preventDefault();
    form = item;
    document.getElementById('subscriptionTitle').textContent = item.dataset.title;
    document.getElementById('subscriptionDescription').textContent = item.dataset.text;
    document.getElementById('confirmSubscription').textContent = item.dataset.confirm;
    dialog.returnValue = '';
    dialog.showModal();
  }));
  dialog.addEventListener('close', () => {
    if (dialog.returnValue === 'confirm') form.submit();   // submit() skips the handler above
  });
})();
