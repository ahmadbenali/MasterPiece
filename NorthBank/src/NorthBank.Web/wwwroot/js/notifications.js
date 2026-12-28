// Keeps the number on the bell up to date and plays a short sound when a new message arrives, also in a tab in the background.
(() => {
  const bell = document.querySelector('.nav-bell, .notification-button');
  if (!bell) return;
  const login = document.body.dataset.help;   // person and login
  const key = 'northbank-heard';              // "login:id" of the newest message, shared by all tabs so only one of them plays
  let audio;
  let waiting = false;

  // a browser plays no sound before the first click or key on the page
  const unlock = () => audio?.resume();
  document.addEventListener('pointerdown', unlock);
  document.addEventListener('keydown', unlock);

  async function play() {
    if (waiting) return;
    waiting = true;
    try {
      audio ??= new AudioContext();
      await audio.resume();   // waits for that first click if it must
      [[660, 0], [880, .14]].forEach(([pitch, delay]) => {
        const start = audio.currentTime + delay;
        const tone = audio.createOscillator();
        const volume = audio.createGain();
        tone.frequency.value = pitch;
        volume.gain.setValueAtTime(0, start);
        volume.gain.linearRampToValueAtTime(.15, start + .02);
        volume.gain.exponentialRampToValueAtTime(.001, start + .4);
        tone.connect(volume).connect(audio.destination);
        tone.start(start);
        tone.stop(start + .4);
      });
    } catch {
      // no sound on this device: the number on the bell still changes
    } finally {
      waiting = false;
    }
  }

  function showCount(count) {
    let badge = bell.querySelector('.nav-bell-count');
    bell.setAttribute('aria-label', count === 0 ? 'Notifications' : `Notifications, ${count} new`);
    if (count === 0) { badge?.remove(); return; }
    if (!badge) {
      badge = document.createElement('span');
      badge.className = 'nav-bell-count';
      badge.setAttribute('aria-hidden', 'true');
      bell.append(badge);
    }
    badge.textContent = count > 99 ? '99+' : count;
  }

  async function check() {
    try {
      const response = await fetch('/notification/unread');
      if (response.redirected) { clearInterval(timer); return; }   // this login ended
      if (!response.ok) return;
      const { count, newestId } = await response.json();
      showCount(count);
      const [heardLogin, heardId] = (localStorage.getItem(key) ?? '').split(':');
      const sameLogin = heardLogin === login;
      if (sameLogin && newestId <= Number(heardId)) return;
      localStorage.setItem(key, `${login}:${newestId}`);
      if (sameLogin) play();   // the first check after a login is silent: those messages are not new
    } catch {
      // no connection: the next check tries again
    }
  }

  const timer = setInterval(check, 10000);
  check();
})();
