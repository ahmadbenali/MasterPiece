// Change email or password: 1. type the current password, 2. type the new value, 3. see if it worked.
// The server checks the password in both steps, so skipping step 1 here changes nothing.
(() => {
  const dialog = document.getElementById('adminSettingsDialog');
  const form = document.getElementById('adminSettingsForm');
  const result = document.getElementById('adminSettingsResult');
  const title = document.getElementById('adminSettingsTitle');
  const submit = document.getElementById('adminSettingsSubmit');
  const next = document.getElementById('adminSettingsNext');
  const texts = {
    email: {title: 'Change email', url: '/admin/changeemail', done: 'Email changed', text: 'Use the new email next time you log in.'},
    password: {title: 'Change password', url: '/admin/changepassword', done: 'Password changed', text: 'Use the new password next time you log in.'},
  };
  let editing;   // 'email' or 'password'
  let step;      // 'check', then the same as editing
  let changed = false;

  function show(name) {
    step = name;
    result.hidden = true;
    form.hidden = false;
    dialog.classList.remove('settings-complete', 'settings-failed');
    title.textContent = texts[editing].title;
    submit.textContent = step === 'check' ? 'Continue' : 'Save';
    form.querySelectorAll('[data-step]').forEach(part => {
      part.hidden = part.dataset.step !== step;
      part.disabled = part.hidden && part.dataset.step !== 'check';   // the typed password is sent again with the change
    });
    form.querySelector(`[data-step="${step}"] input`).focus();
  }

  function showResult(error) {
    form.hidden = true;
    result.hidden = false;
    result.classList.toggle('transfer-success-popup', !error);
    dialog.classList.add('settings-complete');
    dialog.classList.toggle('settings-failed', Boolean(error));
    document.getElementById('adminSettingsMark').setAttribute('d', error ? 'M18 18l16 16M34 18L18 34' : 'M15 27l8 8 14-16');
    document.getElementById('adminSettingsResultTitle').textContent = error ? (step === 'check' ? 'Password not accepted' : 'Nothing changed') : texts[editing].done;
    document.getElementById('adminSettingsResultText').textContent = error || texts[editing].text;
    next.textContent = error ? 'Try again' : 'Done';
    next.focus();
  }

  document.querySelectorAll('[data-change]').forEach(button => button.addEventListener('click', () => {
    editing = button.dataset.change;
    dialog.showModal();
    show('check');
  }));

  form.addEventListener('input', () => form.elements.confirmPassword.setCustomValidity(''));
  submit.addEventListener('click', () => {
    const {newPassword, confirmPassword} = form.elements;
    confirmPassword.setCustomValidity(newPassword.value === confirmPassword.value ? '' : 'The new passwords do not match.');
  });

  form.addEventListener('submit', async event => {
    event.preventDefault();
    submit.disabled = true;
    try {
      const response = await fetch(step === 'check' ? '/admin/checkpassword' : texts[editing].url, {method: 'POST', body: new FormData(form)});
      if (response.redirected) { location.reload(); return; }   // no longer logged in: the server sent the login page
      if (!response.ok) throw new Error();
      const {error} = await response.json();
      if (!dialog.open) { if (!error && step !== 'check') location.reload(); return; }   // closed while waiting
      if (!error && step === 'check') show(editing);
      else { changed = !error; showResult(error); }
    } catch {
      showResult('The bank did not answer. Please try again.');
    } finally {
      submit.disabled = false;
    }
  });

  next.addEventListener('click', () => {
    if (changed) { dialog.close(); return; }
    if (step === 'check') form.elements.currentPassword.value = '';
    show(step);
  });
  dialog.querySelector('[data-settings-close]').addEventListener('click', () => dialog.close());
  dialog.addEventListener('close', () => {
    form.reset();   // never leave a typed password in the page
    if (changed) location.reload();   // show the new email
  });
})();
