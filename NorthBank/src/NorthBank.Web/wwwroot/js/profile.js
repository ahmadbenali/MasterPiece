(() => {
  const byId = id => document.getElementById(id);
  document.querySelectorAll('[data-close]').forEach(button => button.addEventListener('click', () => button.closest('dialog').close()));

  // name and phone: one form, the popup shows only the field that was clicked
  const profileForm = byId('profileForm');
  document.querySelectorAll('[data-edit-profile]').forEach(button => button.addEventListener('click', () => {
    profileForm.reset();   // forget what a cancelled popup left behind
    const input = byId(button.dataset.editProfile);
    profileForm.querySelectorAll('.field').forEach(field => field.hidden = !field.contains(input));
    byId('profileEditTitle').textContent = button.textContent;
    byId('profileEditDialog').showModal();
    input.focus();
  }));

  // photo: cut the middle square and make it small here, so the server gets a small PNG without hidden data such as the GPS place
  const photoForm = byId('photoForm');
  const photo = byId('profilePhoto');
  byId('openPhotoEditor').addEventListener('click', () => { photoForm.reset(); photo.setCustomValidity(''); byId('photoEditDialog').showModal(); });
  photo.addEventListener('change', () => photo.setCustomValidity(''));
  photoForm.addEventListener('submit', async event => {
    if (event.submitter?.hasAttribute('formaction')) return;   // "Remove photo"
    event.preventDefault();
    try {
      const bitmap = await createImageBitmap(photo.files[0]);
      const canvas = document.createElement('canvas');
      canvas.width = canvas.height = 256;
      const side = Math.min(bitmap.width, bitmap.height);
      canvas.getContext('2d').drawImage(bitmap, (bitmap.width - side) / 2, (bitmap.height - side) / 2, side, side, 0, 0, 256, 256);
      const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/png'));
      const files = new DataTransfer();
      files.items.add(new File([blob], 'photo.png', { type: 'image/png' }));
      photo.files = files.files;
      photoForm.submit();
    } catch {
      photo.setCustomValidity('This picture could not be opened. Choose another one.');
      photo.reportValidity();
    }
  });

  const passwordDialog = byId('passwordEditDialog');
  const passwordForm = byId('passwordForm');
  const current = byId('currentPassword');
  const next = byId('newPassword');
  const confirm = byId('confirmPassword');
  const message = byId('passwordMessage');
  function showDone(done) {
    byId('passwordEditor').hidden = done;
    byId('passwordDone').hidden = !done;
    passwordDialog.classList.toggle('is-complete', done);
    passwordDialog.setAttribute('aria-labelledby', done ? 'passwordDoneTitle' : 'passwordEditTitle');
  }
  const openPassword = () => { showDone(false); if (!passwordDialog.open) passwordDialog.showModal(); };
  byId('openPasswordEditor').addEventListener('click', openPassword);
  // device-alerts.js sends the customer here after "No, log it out"
  const openFromLink = () => {
    if (location.hash !== '#password') return;
    history.replaceState(null, '', location.pathname);   // a refresh must not open it again
    openPassword();
  };
  addEventListener('hashchange', openFromLink);
  openFromLink();
  passwordDialog.addEventListener('close', () => { passwordForm.reset(); message.textContent = ''; });
  passwordForm.addEventListener('input', () => { next.setCustomValidity(''); confirm.setCustomValidity(''); message.textContent = ''; });
  passwordForm.addEventListener('submit', async event => {
    event.preventDefault();
    next.setCustomValidity(next.value === current.value ? 'Choose a different password.' : '');
    confirm.setCustomValidity(confirm.value === next.value ? '' : 'Passwords do not match.');
    if (!passwordForm.reportValidity()) return;
    const button = passwordForm.querySelector('[type=submit]');
    button.disabled = true;
    try {
      const response = await fetch(passwordForm.action, { method: 'POST', body: new FormData(passwordForm) });
      const { error } = await response.json();
      if (error) { message.textContent = error; return; }
      passwordForm.reset();
      showDone(true);
      byId('passwordDone').querySelector('button').focus();
    } catch {
      message.textContent = 'We could not reach the bank. Reload the page and try again.';
    } finally { button.disabled = false; }
  });
})();
