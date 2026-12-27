// "Is this you?" when another device is logged in to the same account. The server decides what to ask; this only shows it.
(() => {
  const token = document.querySelector('#logoutForm [name=__RequestVerificationToken]')?.value;
  if (!token) return;

  const dialog = document.createElement('dialog');
  dialog.className = 'preview-dialog secure-dialog device-alert';
  dialog.setAttribute('aria-labelledby', 'deviceAlertTitle');
  dialog.setAttribute('aria-describedby', 'deviceAlertText');
  // the title gets the focus: a person who is typing must not answer by accident
  dialog.innerHTML = `<h2 id="deviceAlertTitle" tabindex="-1" autofocus>Is this you?</h2>
    <p id="deviceAlertText">Another device is logged in to your account.</p>
    <div class="device-alert-login"><strong></strong><span></span></div>
    <div class="device-alert-actions"><button type="button" class="btn-wise btn-outline" data-mine="true">Yes, it's me</button>
    <button type="button" class="btn-wise btn-dark" data-mine="false">No, log it out</button></div>
    <p class="secure-error" role="alert"></p>`;
  document.body.append(dialog);
  const buttons = dialog.querySelectorAll('button');
  const error = dialog.querySelector('.secure-error');
  let shown = null;   // the login in the popup
  let checking = false;
  let answering = false;
  let answers = 0;    // a check that started before an answer is too old to show

  function show(login) {
    if (login?.sessionId === shown && dialog.open === (login !== null)) return;
    if (!login) {   // answered in another tab, or that device logged out
      shown = null;
      dialog.close();
      return;
    }
    if (!dialog.open && document.querySelector('dialog[open]')) return;   // do not cover the transfer PIN; ask again later
    shown = login.sessionId;
    dialog.querySelector('strong').textContent = login.device;   // text, never HTML: the browser wrote it
    dialog.querySelector('span').textContent = `Logged in ${login.at}`;
    error.textContent = '';
    if (!dialog.open) dialog.showModal();
  }

  async function check() {
    if (checking || answering || document.hidden) return;
    checking = true;
    const before = answers;
    try {
      const response = await fetch('/customer/otherlogin');
      if (response.redirected) location.href = '/account/login';   // this login was ended
      else if (response.ok) {
        const login = response.status === 204 ? null : await response.json();
        if (before === answers) show(login);
      }
    } catch {
      // no connection: the next check tries again
    } finally {
      checking = false;
    }
  }

  async function answer(mine) {
    if (answering) return;
    answering = true;
    answers++;
    buttons.forEach(button => { button.disabled = true; });
    let done = false;
    try {
      const response = await fetch('/customer/answerlogin', {
        method: 'POST',
        headers: { RequestVerificationToken: token },
        body: new URLSearchParams({ sessionId: shown, mine })
      });
      done = response.ok && !response.redirected;
    } catch {}
    buttons.forEach(button => { button.disabled = false; });
    answering = false;
    if (!done) {
      error.textContent = 'That did not work. Please try again.';
      return;
    }
    shown = null;
    dialog.close();
    if (mine) check();   // maybe there is one more
    else location.href = '/customer/profile#password';
  }

  buttons.forEach(button => button.addEventListener('click', () => answer(button.dataset.mine === 'true')));
  dialog.addEventListener('cancel', event => event.preventDefault());   // Escape is not an answer
  document.addEventListener('visibilitychange', check);
  setInterval(check, 10000);
  check();
})();
