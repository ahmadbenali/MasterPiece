// "Change PIN" and "Change limits" on the Security page: the password first, then the change. The server checks the password both times.
(() => {
  const byId = id => document.getElementById(id);
  const marks = {
    lock: '<rect class="anim-mark" x="15" y="24" width="22" height="16" rx="4" pathLength="1"/><path class="anim-mark" d="M19 24v-5a7 7 0 0 1 14 0v5" pathLength="1"/>',
    right: '<circle class="anim-circle" cx="26" cy="26" r="22" pathLength="1"/><path class="anim-mark" d="M15 27l8 8 14-16" pathLength="1"/>',
    wrong: '<circle class="anim-circle" cx="26" cy="26" r="22" pathLength="1"/><path class="anim-mark" d="M18 18l16 16M34 18L18 34" pathLength="1"/>'
  };

  // check: a message when the typed values cannot be right; clear: runs when the popup closes; saved: runs when the bank accepted it
  function secureDialog(dialog, { check = () => '', clear = () => {}, saved = () => {} }) {
    const [passwordForm, changeForm] = dialog.querySelectorAll('form');
    const password = passwordForm.elements.currentPassword;
    const message = dialog.querySelector('.secure-error');
    let opened = 0;   // a new number for each opening, so a late answer cannot change a popup that was closed

    // a new element each time, so the animation plays again
    function icon(state) {
      dialog.querySelector('.secure-icon').innerHTML = `<div class="transfer-error-icon is-${state}"><svg viewBox="0 0 52 52" width="44" height="44" fill="none" stroke="currentColor" stroke-width="4" stroke-linecap="round" stroke-linejoin="round">${marks[state]}</svg></div>`;
    }

    function show(step) {
      dialog.querySelectorAll('[data-step]').forEach(part => { part.hidden = part.dataset.step !== step; });
      dialog.classList.toggle('is-complete', step === 'done');
      message.textContent = '';
      dialog.querySelector(`[data-step=${step}] :is(input:not([type=hidden]),button)`).focus();
    }

    function wrong(text) {
      icon('wrong');
      message.textContent = text;
      dialog.classList.remove('is-wrong');
      void dialog.offsetWidth;   // starts the shake again after a second mistake
      dialog.classList.add('is-wrong');
    }

    // sends the form; true = the bank accepted it
    async function send(form, data) {
      const button = form.querySelector('[type=submit]');
      const mine = opened;
      button.disabled = true;
      message.textContent = '';
      let error;
      try {
        const response = await fetch(form.action, { method: 'POST', body: data });
        ({ error } = await response.json());
      } catch {
        error = 'We could not reach the bank. Reload the page and try again.';
      } finally { button.disabled = false; }
      if (!error && form === changeForm) saved();   // also when the popup was closed while the bank worked
      if (mine !== opened || !dialog.open) return false;
      if (error) wrong(error);
      return !error;
    }

    document.querySelector(`[data-open-secure=${dialog.id}]`).addEventListener('click', () => {
      opened++;
      icon('lock');
      dialog.showModal();
      show('password');
    });
    dialog.querySelectorAll('[data-secure-close]').forEach(button => button.addEventListener('click', () => dialog.close()));
    dialog.addEventListener('close', () => {
      passwordForm.reset();
      changeForm.reset();
      clear();
      dialog.classList.remove('is-wrong', 'is-complete');
    });

    passwordForm.addEventListener('submit', async event => {
      event.preventDefault();
      if (await send(passwordForm, new FormData(passwordForm))) {
        icon('right');
        show('change');
      } else password.select();
    });

    changeForm.addEventListener('submit', async event => {
      event.preventDefault();
      const problem = check();
      if (problem) { wrong(problem); return; }
      const data = new FormData(changeForm);
      data.set('currentPassword', password.value);
      if (await send(changeForm, data)) {
        icon('right');
        show('done');
      }
    });
  }

  const newPin = byId('newPin');
  const confirmPin = byId('confirmPin');
  function clearPins() {
    [newPin, confirmPin].forEach(input => { input.value = ''; input.dispatchEvent(new Event('input')); });   // empties the 4 boxes
  }
  newPin.addEventListener('input', () => { if (newPin.value.length === 4) confirmPin.focus(); });
  secureDialog(byId('pinDialog'), {
    clear: clearPins,
    check() {
      if (newPin.value === confirmPin.value) return '';
      clearPins();
      newPin.focus();
      return 'The two PINs are not the same. Type them again.';
    }
  });

  const limits = [byId('dailyLimit'), byId('perTransferLimit')];
  if (byId('limitsDialog')) secureDialog(byId('limitsDialog'), {
    check: () => limits[1].valueAsNumber > limits[0].valueAsNumber ? 'The limit for one transfer cannot be higher than the daily limit.' : '',
    // the page behind the popup shows the new limits without a reload
    saved: () => limits.forEach(input => {
      input.defaultValue = input.value;
      document.querySelector(`[data-limit=${input.name}]`).textContent = input.valueAsNumber.toLocaleString('en-US', { style: 'currency', currency: 'USD' });
    })
  });
})();
