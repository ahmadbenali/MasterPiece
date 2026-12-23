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
  let logoutDestination;
  logoutLinks.forEach(link => link.addEventListener('click', event => {
    event.preventDefault();
    logoutDestination = link.href;
    logoutDialog.showModal();
  }));
  logoutDialog.querySelector('[data-logout-cancel]').addEventListener('click', () => logoutDialog.close());
  logoutDialog.querySelector('[data-logout-confirm]').addEventListener('click', () => window.location.assign(logoutDestination));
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
  empty.textContent = 'No sample transactions match your search.';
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
  confirmation.innerHTML = '<div class="tracking-header"><h2 id="cardFreezeTitle"></h2><button type="button" class="close-dialog" data-card-cancel aria-label="Close confirmation">×</button></div><p class="card-freeze-account">Premier debit card · •••• 1234</p><p id="cardFreezeCopy"></p><div class="button-row"><button type="button" class="btn-wise btn-dark" data-card-confirm></button><button type="button" class="btn-wise btn-outline" data-card-cancel autofocus>Cancel</button></div>';
  document.body.append(confirmation);
  let nextFrozen = false;
  let freezeTimer;
  const result = document.createElement('div');
  result.className = 'card-freeze-result';
  result.hidden = true;
  result.innerHTML = '<div class="freeze-art" aria-hidden="true"><div class="animated-bank-card"><span>northBank</span><i class="freeze-chip"></i><strong>•••• &nbsp; •••• &nbsp; 1234</strong><small>PREMIER DEBIT</small><div class="card-frost"></div></div><span class="ice-flake flake-one">❄</span><span class="ice-flake flake-two">❄</span><span class="ice-flake flake-three">❄</span></div><h2 id="cardFreezeResultTitle"></h2><p id="cardFreezeResultCopy"></p><small>Card controls are illustrative in this preview.</small><button type="button" class="btn-wise btn-dark" data-card-done>Back to my card</button>';
  const cardStar = document.createElement('img');
  cardStar.className = 'card-brand-star';
  cardStar.src = '../../assets/northbank-favicon.svg';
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
    document.getElementById('cardFreezeTitle').textContent = nextFrozen ? 'Request to freeze your card?' : 'Cancel freeze request?';
    document.getElementById('cardFreezeCopy').textContent = nextFrozen
      ? 'A request to freeze this card will be sent to a northBank admin for approval. This changes the preview only.'
      : 'Withdraw your freeze request and keep this card active? This changes the preview only.';
    confirmation.querySelector('[data-card-confirm]').textContent = nextFrozen ? 'Send freeze request' : 'Cancel request';
    confirmation.showModal();
  });
  confirmation.querySelectorAll('[data-card-cancel]').forEach(button => button.addEventListener('click', () => confirmation.close()));
  confirmation.querySelector('[data-card-confirm]').addEventListener('click', () => {
    cardFreezeButton.setAttribute('aria-pressed', String(nextFrozen));
    cardFreezeButton.textContent = nextFrozen ? 'Cancel freeze request' : 'Freeze card';
    const status = document.getElementById('cardStatus');
    status.textContent = nextFrozen ? 'Freeze pending · Admin approval' : 'Active';
    status.classList.toggle('warn', nextFrozen);
    document.querySelector('.debit-card')?.classList.toggle('is-frozen', nextFrozen);
    originalParts.forEach(part => part.hidden = true);
    result.hidden = false;
    confirmation.classList.add('show-freeze-result');
    confirmation.classList.toggle('is-thawing', !nextFrozen);
    confirmation.setAttribute('aria-labelledby', 'cardFreezeResultTitle');
    confirmation.setAttribute('aria-describedby', 'cardFreezeResultCopy');
    document.getElementById('cardFreezeResultTitle').textContent = nextFrozen ? 'Freeze request sent' : 'Your card is active';
    document.getElementById('cardFreezeResultCopy').textContent = nextFrozen ? 'Your request to freeze Premier debit · •••• 1234 is pending admin approval.' : 'Your freeze request was cancelled. Premier debit · •••• 1234 stays active.';
    result.querySelector('[data-card-done]').focus();
    freezeTimer = setTimeout(closeFreezeResult, nextFrozen ? 3500 : 4400);
  });
}
