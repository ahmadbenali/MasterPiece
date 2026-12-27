// one click only; the server also refuses a second one.
// The button is not disabled, because then the browser would not send whether it was "Move in" or "Move out".
document.querySelectorAll('main form:not([data-confirm])').forEach(form => {
  let sent = false;
  form.addEventListener('submit', event => {
    if (sent) event.preventDefault();
    sent = true;
  });
});
