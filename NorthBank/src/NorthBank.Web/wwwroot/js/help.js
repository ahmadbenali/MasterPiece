// The Help panel on every logged-in page. It sends a question and shows the answer; it cannot change anything.
(() => {
  const token = document.querySelector('#logoutForm [name=__RequestVerificationToken]')?.value;
  if (!token) return;

  // every page starts with the panel closed; opening it shows this login's last questions again. Own numbers are never stored.
  const storageKey = 'northbank-help';
  const owner = document.body.dataset.help;
  function load() {
    try {
      const saved = JSON.parse(sessionStorage.getItem(storageKey));
      if (saved?.owner === owner) return saved;
    } catch {}
    return { owner, turns: [] };
  }
  let chat = load();
  const save = () => { try { sessionStorage.setItem(storageKey, JSON.stringify(chat)); } catch {} };
  document.getElementById('logoutForm').addEventListener('submit', () => { try { sessionStorage.removeItem(storageKey); } catch {} });

  // text always goes in as text, never as HTML
  function make(tag, className, text) {
    const element = document.createElement(tag);
    if (className) element.className = className;
    if (text) element.textContent = text;
    return element;
  }

  const icon = path => `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="${path}"/></svg>`;
  const chatIcon = icon('M20 11.5a7.5 7.5 0 0 1-7.5 7.5H5l1.6-3A7.5 7.5 0 1 1 20 11.5ZM9 10h7M9 13.5h4.5');

  const opener = make('button', 'help-open');
  opener.innerHTML = `${chatIcon}<span>Help</span>`;
  opener.type = 'button';
  opener.setAttribute('aria-expanded', 'false');
  opener.setAttribute('aria-controls', 'helpPanel');
  const panel = make('section', 'help-panel');
  panel.id = 'helpPanel';
  panel.hidden = true;
  panel.setAttribute('role', 'dialog');
  panel.setAttribute('aria-labelledby', 'helpTitle');
  panel.innerHTML = `<header><span class="help-mark">${chatIcon}</span><div><h2 id="helpTitle">northBank Help</h2><p>Answers questions. It cannot change anything.</p></div>
    <button type="button" class="help-close" aria-label="Close help">${icon('M6 6l12 12M18 6L6 18')}</button></header>
    <div class="help-chat" role="log" aria-live="polite" tabindex="0" aria-label="Conversation"></div>
    <form><div><input id="helpQuestion" aria-label="Your question" placeholder="Ask a question" maxlength="300" autocomplete="off" dir="auto" required>
    <button type="submit" aria-label="Ask">${icon('M12 19V5M6 11l6-6 6 6')}</button></div>
    <p>An AI outside the bank reads your question. Do not type passwords, PINs or names.</p></form>`;
  document.body.append(opener, panel);
  const log = panel.querySelector('.help-chat');
  const form = panel.querySelector('form');
  const input = panel.querySelector('input');
  const send = form.querySelector('button');

  function add(element) {
    log.append(element);
    return element;
  }

  // a new message slides in; messages from before are just there
  const calm = matchMedia('(prefers-reduced-motion:reduce)');
  function arrive(element) {
    if (!calm.matches) element.animate([{ opacity: 0, transform: 'translateY(10px)' }, { opacity: 1, transform: 'none' }],
      { duration: 320, easing: 'cubic-bezier(.16,1,.3,1)' });
    return element;
  }

  // the last question at the top, so a long answer is read from its start
  function showLastTurn(behavior) {
    const last = [...log.querySelectorAll('.help-question')].at(-1);
    log.scrollTo({ top: last ? last.offsetTop - 16 : 0, behavior: calm.matches ? 'instant' : behavior });
  }

  function showAnswer(answer) {
    const box = make('div', 'help-answer');
    const text = make('p', 'help-text', answer.text);
    text.dir = 'auto';
    box.append(text);
    if (answer.numbers) {
      const numbers = make('div', 'help-numbers');
      numbers.append(make('strong', '', answer.numbers.title));
      const list = make('dl');
      answer.numbers.rows.forEach(row => {
        const line = make('div');
        line.append(make('dt', '', row.name), make('dd', '', row.value));
        list.append(line);
      });
      numbers.append(list);
      box.append(numbers);
    } else if (answer.hadNumbers) box.append(make('p', 'help-note', 'Ask again to see your current numbers.'));
    answer.sources.forEach(source => {
      if (source.url) {
        const link = make('a', 'help-link', `Open ${source.label}`);
        link.href = source.url;
        box.append(link);
      }
      box.append(make('small', '', `${answer.fromAi ? 'AI answer from the article' : 'Help article'}: ${source.title}`));
    });
    return add(box);
  }

  let suggestions;
  async function suggest() {
    try {
      suggestions ??= await (await fetch(`/help/suggestions?page=${encodeURIComponent(location.pathname)}`)).json();
    } catch { return; }
    const box = make('div', 'help-suggestions');
    suggestions.forEach(text => {
      const button = make('button', '', text);
      button.type = 'button';
      button.addEventListener('click', () => ask(text));
      box.append(button);
    });
    arrive(add(box));
  }

  async function ask(question) {
    if (send.disabled) return;
    send.disabled = true;
    log.querySelectorAll('.help-suggestions,.help-hello').forEach(box => box.remove());
    arrive(add(make('p', 'help-question', question))).dir = 'auto';
    const waiting = arrive(add(make('p', 'help-wait', 'Looking for the answer')));
    waiting.append(make('i'), make('i'), make('i'));
    showLastTurn('smooth');
    let answer, error;
    try {
      const response = await fetch('/help/ask', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', RequestVerificationToken: token },
        body: JSON.stringify({ question, previous: chat.turns.at(-1)?.question })
      });
      if (response.status === 429) error = 'You asked many questions. Wait a minute and try again.';
      else if (response.redirected) error = 'You are logged out. Log in and try again.';
      else {
        const result = await response.json();
        if (response.ok) answer = result; else error = result.error;
      }
    } catch { error = 'Help did not answer. Reload the page and try again.'; }
    waiting.remove();
    send.disabled = false;
    if (error) {
      arrive(add(make('p', 'help-error', error))).setAttribute('role', 'alert');
      input.value ||= question;
    } else {
      arrive(showAnswer(answer));
      if (answer.sources.length !== 1) await suggest();   // no clear answer
      chat.turns = [...chat.turns, { question, answer: { ...answer, numbers: null, hadNumbers: !!answer.numbers } }].slice(-6);
      save();
    }
    showLastTurn('smooth');
  }

  function toggle(open, focus = true) {
    panel.hidden = !open;
    opener.hidden = open;
    opener.setAttribute('aria-expanded', String(open));
    if (open && log.childElementCount === 0) {
      chat.turns.forEach(turn => {
        add(make('p', 'help-question', turn.question)).dir = 'auto';
        showAnswer(turn.answer);
      });
      if (chat.turns.length === 0) {
        add(make('p', 'help-hello', 'Ask me how something works. For example:'));
        suggest();
      }
    }
    if (open) showLastTurn('instant');
    if (focus) (open ? input : opener).focus();
  }

  opener.addEventListener('click', () => toggle(true));
  panel.querySelector('.help-close').addEventListener('click', () => toggle(false));
  panel.addEventListener('keydown', event => { if (event.key === 'Escape') toggle(false); });
  form.addEventListener('submit', event => {
    event.preventDefault();
    const question = input.value.trim();
    if (!question || send.disabled) return;
    input.value = '';
    ask(question);
  });
  // the Back button can bring a page back exactly as it was left: close the panel there too, and read the newest chat
  addEventListener('pageshow', event => {
    if (!event.persisted) return;
    chat = load();
    log.replaceChildren();
    toggle(false, false);
  });
})();
