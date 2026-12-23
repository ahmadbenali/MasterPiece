// Static presentation controls only. No authentication, APIs or data storage.
// Shared entrance and hover motion for user workspace panels only.
(() => {
  if (!document.querySelector('nav[aria-label="User navigation"]')) return;
  const selector = '.card-wise,.stat-card';
  const cards = [...document.querySelectorAll('main .card-wise,main .stat-card')]
    .filter(card => !card.parentElement.closest(selector));
  const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
  cards.forEach((card, index) => {
    card.classList.add('user-motion-card');
    if (reducedMotion.matches) return;
    card.style.setProperty('--user-card-delay', `${Math.min(index, 7) * 70}ms`);
    card.classList.add('user-card-enter');
    card.addEventListener('animationend', event => {
      if (event.target !== card || event.animationName !== 'user-card-arrive') return;
      card.classList.remove('user-card-enter');
      card.style.removeProperty('--user-card-delay');
    });
  });
})();
const navigation = document.getElementById('workspaceLinks');
   const toggle = document.getElementById('navToggle');
const logoutLinks = document.querySelectorAll('[data-logout]');
if (logoutLinks.length) {
  const logoutDialog = document.createElement('dialog');
  logoutDialog.className = 'preview-dialog logout-dialog';
  logoutDialog.setAttribute('aria-labelledby', 'logoutTitle');
  logoutDialog.setAttribute('aria-describedby', 'logoutDescription');
  logoutDialog.innerHTML = '<h2 id="logoutTitle">Log out of your account?</h2><p id="logoutDescription">Are you sure you want to log out? You can log in again as a customer or agent.</p><div class="logout-dialog-actions"><button type="button" class="btn-wise btn-outline" data-logout-cancel autofocus>Stay logged in</button><button type="button" class="btn-wise btn-dark" data-logout-confirm>Log out</button></div>';

    document.body.append(logoutDialog);
    logoutLinks.forEach(link => link.addEventListener('click', event => {
        event.preventDefault();
        logoutDialog.showModal();
    }));
    logoutDialog.querySelector('[data-logout-cancel]').addEventListener('click', () => logoutDialog.close());
    logoutDialog.querySelector('[data-logout-confirm]').addEventListener('click', () => window.location.assign('/account/logout'));
}
function closeNavigation() {
  navigation?.classList.remove('is-open');
  toggle?.setAttribute('aria-expanded', 'false');
}
// Keep connected tabs visible only alongside the green hero.
const workspaceHeader = document.querySelector('.workspace-header');
const workspaceHero = document.querySelector('.workspace-main > .page-hero');
if (workspaceHeader && workspaceHero) {
  let headerFramePending = false;
  function updateHeaderVisibility() {
    headerFramePending = false;
    const hidden = workspaceHero.getBoundingClientRect().bottom <= workspaceHeader.offsetHeight;
    if (workspaceHeader.classList.contains('is-past-hero') === hidden) return;
    workspaceHeader.classList.toggle('is-past-hero', hidden);
    workspaceHeader.inert = hidden;
    if (hidden) closeNavigation();
  }
  function scheduleHeaderVisibility() {
    if (headerFramePending) return;
    headerFramePending = true;
    requestAnimationFrame(updateHeaderVisibility);
  }
  window.addEventListener('scroll', scheduleHeaderVisibility, { passive: true });
  window.addEventListener('resize', scheduleHeaderVisibility);
  window.addEventListener('pageshow', scheduleHeaderVisibility);
  const headerSizeObserver = new ResizeObserver(scheduleHeaderVisibility);
  headerSizeObserver.observe(workspaceHeader);
  headerSizeObserver.observe(workspaceHero);
  updateHeaderVisibility();
}

toggle?.addEventListener('click', () => {
  const expanded = navigation.classList.toggle('is-open');
  toggle.setAttribute('aria-expanded', String(expanded));
  toggle.setAttribute('aria-label', expanded ? 'Close navigation' : 'Open navigation');
});
document.addEventListener('click', event => {
  if (!event.target.closest('.workspace-links, #navToggle')) closeNavigation();
});
document.addEventListener('keydown', event => {
  if (event.key === 'Escape') {
    const expanded = toggle?.getAttribute('aria-expanded') === 'true';
    closeNavigation();
    if (expanded) toggle.focus();
  }
});
document.querySelectorAll('[data-route]').forEach(form => {
  form.addEventListener('submit', event => {
    event.preventDefault();
    window.location.href = form.dataset.route;
  });
});
const toast = document.getElementById('toast');
let toastTimer;
function showToast(message) {
  clearTimeout(toastTimer);
  toast.textContent = message;
  toast.hidden = false;
  toastTimer = setTimeout(() => { toast.hidden = true; }, 4500);
}
document.querySelectorAll('[data-toast]').forEach(button => {
  button.addEventListener('click', () => showToast(button.dataset.toast));
});
const dialog = document.getElementById('previewDialog');
document.querySelectorAll('[data-info]').forEach(button => {
  button.addEventListener('click', () => {
    document.getElementById('dialogCopy').textContent = button.dataset.info;
    dialog.showModal();
  });
});
document.querySelectorAll('.close-dialog, [data-dialog-close]').forEach(button => {
  button.addEventListener('click', () => dialog.close());
});
document.querySelectorAll('[data-search]').forEach(input => {
  const table = input.closest('.card-wise').querySelector('table');
  const empty = document.createElement('p');
  empty.className = 'small-copy mt-3';
  empty.textContent = 'No transactions match your search.';
  empty.hidden = true;
  table.parentElement.after(empty);
  input.addEventListener('input', () => {
    const value = input.value.trim().toLowerCase();
    const rows = [...table.querySelectorAll('tbody tr')];
    rows.forEach(row => { row.hidden = !row.textContent.toLowerCase().includes(value); });
    empty.hidden = rows.some(row => !row.hidden);
  });
});
const cardFreezeButton = document.querySelector('[data-card-freeze]');
if (cardFreezeButton) {
  const confirmation = document.createElement('dialog');
  confirmation.className = 'preview-dialog card-freeze-dialog';
  confirmation.setAttribute('aria-labelledby', 'cardFreezeTitle');
  confirmation.setAttribute('aria-describedby', 'cardFreezeCopy');
  confirmation.innerHTML = '<div class="tracking-header"><h2 id="cardFreezeTitle"></h2><button type="button" class="close-dialog" data-card-cancel aria-label="Close confirmation">×</button></div><form><p class="card-freeze-account"></p><p id="cardFreezeCopy"></p><div class="field"><label for="cardPassword">Current password</label><input id="cardPassword" name="currentPassword" type="password" autocomplete="current-password"></div><p id="cardFreezeError" role="alert"></p><div class="button-row"><button type="submit" class="btn-wise btn-dark" data-card-confirm></button><button type="button" class="btn-wise btn-outline" data-card-cancel autofocus>Cancel</button></div></form>';
  const cardLabel = `Debit card · •••• ${cardFreezeButton.dataset.last4}`;
  confirmation.querySelector('.card-freeze-account').textContent = cardLabel;
  const freezeForm = confirmation.querySelector('form');
  const freezeError = confirmation.querySelector('#cardFreezeError');
  const passwordInput = confirmation.querySelector('#cardPassword');
  document.body.append(confirmation);
  let nextFrozen = false;
  let freezeTimer;
  const result = document.createElement('div');
  result.className = 'card-freeze-result';
  result.hidden = true;
  result.innerHTML = '<div class="freeze-art" aria-hidden="true"><div class="animated-bank-card"><span>northBank</span><i class="freeze-chip"></i><strong></strong><small>DEBIT</small><div class="card-frost"></div></div><span class="ice-flake flake-one">❄</span><span class="ice-flake flake-two">❄</span><span class="ice-flake flake-three">❄</span></div><h2 id="cardFreezeResultTitle"></h2><p id="cardFreezeResultCopy"></p><button type="button" class="btn-wise btn-dark" data-card-done>Back to my card</button>';
  result.querySelector('strong').textContent = `•••• •••• ${cardFreezeButton.dataset.last4}`;
  const cardStar = document.createElement('img');
  cardStar.className = 'card-brand-star';
  cardStar.src = '/assets/northbank-favicon.svg';
  cardStar.alt = '';
  const animatedCard = result.querySelector('.animated-bank-card');
  animatedCard.prepend(cardStar);
  const shards = document.createElement('div');
  shards.className = 'card-ice-shards';
  shards.setAttribute('aria-hidden', 'true');
  for (let index = 0; index < 12; index++) {
    const shard = document.createElement('i');
    const angle = index * Math.PI / 6;
    shard.style.setProperty('--shard-x', `${Math.round(Math.cos(angle) * (100 + index % 3 * 25))}px`);
    shard.style.setProperty('--shard-y', `${Math.round(Math.sin(angle) * (75 + index % 3 * 20))}px`);
    shard.style.setProperty('--shard-spin', `${index % 2 ? 190 : -150}deg`);
    shards.append(shard);
  }
            animatedCard.append(shards);
  confirmation.append(result);
  const originalParts = [...confirmation.children].filter(child => child !== result);
  function closeFreezeResult() { clearTimeout(freezeTimer); confirmation.close(); }
  result.querySelector('[data-card-done]').addEventListener('click', closeFreezeResult);
  confirmation.addEventListener('close', () => clearTimeout(freezeTimer));
  cardFreezeButton.addEventListener('click', () => {
    clearTimeout(freezeTimer);
    originalParts.forEach(part => part.hidden = false);
    result.hidden = true;
    confirmation.classList.remove('show-freeze-result', 'is-thawing');
    confirmation.setAttribute('aria-labelledby', 'cardFreezeTitle');
    confirmation.setAttribute('aria-describedby', 'cardFreezeCopy');
    nextFrozen = cardFreezeButton.getAttribute('aria-pressed') !== 'true';
    document.getElementById('cardFreezeTitle').textContent = nextFrozen ? 'Freeze your card?' : 'Unfreeze your card?';
    document.getElementById('cardFreezeCopy').textContent = nextFrozen
      ? 'The card stops working at once. You can unfreeze it with your password.'
      : 'Type your password to use this card again.';
    confirmation.querySelector('[data-card-confirm]').textContent = nextFrozen ? 'Freeze card' : 'Unfreeze card';
    freezeForm.reset();
    freezeError.textContent = '';
    passwordInput.required = !nextFrozen;
    passwordInput.closest('.field').hidden = nextFrozen;
    confirmation.showModal();
    if (!nextFrozen) passwordInput.focus();
  });
  confirmation.querySelectorAll('[data-card-cancel]').forEach(button => button.addEventListener('click', () => confirmation.close()));
  freezeForm.addEventListener('submit', async event => {
    event.preventDefault();
    const confirmButton = confirmation.querySelector('[data-card-confirm]');
    const data = new FormData(freezeForm);
    data.append('__RequestVerificationToken', document.querySelector('#cardSettings [name=__RequestVerificationToken]').value);
    confirmButton.disabled = true;
    try {
      const response = await fetch(nextFrozen ? '/customer/freezecard' : '/customer/unfreezecard', { method: 'POST', body: data });
      const { error } = await response.json();
      if (error) { freezeError.textContent = error; return; }
    } catch {
      freezeError.textContent = 'We could not reach the bank. Reload the page and try again.';
      return;
    } finally { confirmButton.disabled = false; }
    freezeForm.reset();
    if (!confirmation.open) confirmation.showModal();   // closed while the bank was answering: still show what happened
    cardFreezeButton.setAttribute('aria-pressed', String(nextFrozen));
    cardFreezeButton.textContent = nextFrozen ? 'Unfreeze card' : 'Freeze card';
    const status = document.getElementById('cardStatus');
    status.textContent = nextFrozen ? 'Frozen' : 'Active';
    status.classList.toggle('warn', nextFrozen);
    document.querySelector('.debit-card')?.classList.toggle('is-frozen', nextFrozen);
    originalParts.forEach(part => part.hidden = true);
    result.hidden = false;
    confirmation.classList.add('show-freeze-result');
    confirmation.classList.toggle('is-thawing', !nextFrozen);
    confirmation.setAttribute('aria-labelledby', 'cardFreezeResultTitle');
    confirmation.setAttribute('aria-describedby', 'cardFreezeResultCopy');
    document.getElementById('cardFreezeResultTitle').textContent = nextFrozen ? 'Your card is frozen' : 'Your card is active';
    document.getElementById('cardFreezeResultCopy').textContent = nextFrozen ? `${cardLabel} is frozen until you unfreeze it.` : `${cardLabel} is active again.`;
    result.querySelector('[data-card-done]').focus();
    freezeTimer = setTimeout(closeFreezeResult, nextFrozen ? 3500 : 4400);
  });
}
