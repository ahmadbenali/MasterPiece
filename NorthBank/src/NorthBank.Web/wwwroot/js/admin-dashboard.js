(() => {
  const chart = document.querySelector('.line-chart');
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  chart?.querySelectorAll('path[stroke]').forEach(path => {
    path.setAttribute('stroke-linecap', 'round');
    path.setAttribute('stroke-linejoin', 'round');
  });
  function revealChart() {
    if (reducedMotion.matches || !chart) return;
    chart.getAnimations({subtree:true}).forEach(animation => animation.cancel());
    chart.querySelectorAll('path[stroke]').forEach((path, index) => {
      path.animate([
        {clipPath:'inset(-9px 100% -9px -9px)',opacity:0},
        {clipPath:'inset(-9px)',opacity:1}
      ], {duration:1200,delay:250 + index * 90,easing:'cubic-bezier(.22,1,.36,1)',fill:'backwards'});
    });
    document.getElementById('trendArea')?.animate([{opacity:0},{opacity:1}], {duration:900,delay:500,fill:'backwards'});
  }
  revealChart();

  // Transaction health donut: every list row owns one slice, and a row with 0 has no slice.
  // Pointing at a slice or a row shows its number in the middle; a click keeps it there.
  const donut = document.getElementById('healthDonut');
  if (donut) {
    const svg = donut.querySelector('svg');
    const middle = donut.querySelector('.donut-middle strong');
    const middleLabel = donut.querySelector('.donut-middle span');
    const total = Number(donut.dataset.total);
    const slices = [...donut.querySelectorAll('button')].map(row => ({row, name:row.dataset.name, count:Number(row.dataset.count), color:row.dataset.color}));
    const drawn = slices.filter(slice => slice.count > 0);
    const center = 120, outer = 108, inner = 74, lift = 7;

    // calls draw with numbers that go from one value to the other; returns a function that stops it
    function tween(from, to, duration, draw) {
      if (reducedMotion.matches) { draw(to); return () => {}; }
      const start = performance.now();
      let frame = requestAnimationFrame(function tick(now) {
        const t = Math.min(1, Math.max(0, (now - start) / duration));
        draw(from + (to - from) * (1 - (1 - t) ** 4));
        if (t < 1) frame = requestAnimationFrame(tick);
      });
      return () => cancelAnimationFrame(frame);
    }

    // a ring segment with soft corners: drawn "corner" smaller on every side, then a round stroke fills it back up
    const at = (radius, angle) => `${(center + radius * Math.sin(angle)).toFixed(2)} ${(center - radius * Math.cos(angle)).toFixed(2)}`;
    function segment(start, end) {
      const gap = 3;
      const corner = Math.max(.5, Math.min(6, ((end - start) * inner - gap) / 2 - .25));
      const big = outer - corner, small = inner + corner;
      const inset = radius => Math.min((end - start) / 2 - .001, (gap / 2 + corner) / radius);
      const a0 = start + inset(big), a1 = end - inset(big), b0 = start + inset(small), b1 = end - inset(small);
      return {corner, path:`M${at(big, a0)}A${big} ${big} 0 ${a1 - a0 > Math.PI ? 1 : 0} 1 ${at(big, a1)}L${at(small, b1)}A${small} ${small} 0 ${b1 - b0 > Math.PI ? 1 : 0} 0 ${at(small, b0)}Z`};
    }

    let pointed = null, pinned = null, shown = total, stop = () => {};
    function show() {
      const active = pointed ?? pinned;
      slices.forEach(slice => {
        slice.row.classList.toggle('is-active', slice === active);
        slice.row.setAttribute('aria-pressed', String(slice === pinned));
        slice.shape?.classList.toggle('is-dim', active !== null && slice !== active);
        if (slice.shape && drawn.length > 1) slice.shape.style.transform = slice === active
          ? `translate(${Math.sin(slice.angle) * lift}px,${-Math.cos(slice.angle) * lift}px)` : '';
      });
      middleLabel.textContent = active ? active.name : 'Total';
      stop();
      stop = tween(shown, active ? active.count : total, 420, value => {
        shown = value;
        middle.textContent = Math.round(value).toLocaleString('en-US');
      });
    }
    function listen(element, slice) {
      element.addEventListener('pointerenter', event => { if (event.pointerType === 'mouse') { pointed = slice; show(); } });
      element.addEventListener('pointerleave', event => { if (event.pointerType === 'mouse') { pointed = null; show(); } });
      element.addEventListener('click', () => { pinned = pinned === slice ? null : slice; show(); });
    }

    const add = (tag, className) => {
      const element = svg.appendChild(document.createElementNS('http://www.w3.org/2000/svg', tag));
      element.setAttribute('class', className);
      return element;
    };
    if (drawn.length === 1) {
      const [slice] = drawn;
      slice.shape = add('circle', 'donut-slice donut-full');
      for (const [name, value] of [['cx', center], ['cy', center], ['r', (outer + inner) / 2]]) slice.shape.setAttribute(name, value);
      slice.shape.style.stroke = slice.color;
      listen(slice.shape, slice);
    } else if (drawn.length > 1) {
      let before = 0;
      drawn.forEach(slice => {
        slice.from = before / total * Math.PI * 2;
        before += slice.count;
        slice.to = before / total * Math.PI * 2;
        slice.angle = (slice.from + slice.to) / 2;
        slice.shape = add('path', 'donut-slice');
        slice.shape.style.fill = slice.shape.style.stroke = slice.color;
      });
      // these copies never move, so a lifted slice cannot slide away from the pointer
      drawn.forEach(slice => { slice.target = add('path', 'donut-target'); listen(slice.target, slice); });
      svg.querySelector('.donut-track').remove();
      tween(0, 1, 1200, sweep => drawn.forEach(slice => {
        const {corner, path} = segment(slice.from * sweep, slice.to * sweep);
        for (const element of [slice.shape, slice.target]) {
          element.setAttribute('d', path);
          element.setAttribute('stroke-width', corner * 2);
        }
      }));
    }

    // the total is the longest number, so it decides the size and the text never touches the ring
    middle.style.fontSize = `${Math.min(17, 88 / middle.textContent.length)}cqw`;
    slices.forEach(slice => {
      listen(slice.row, slice);
      slice.row.addEventListener('focus', () => { if (slice.row.matches(':focus-visible')) { pointed = slice; show(); } });
      slice.row.addEventListener('blur', () => { pointed = null; show(); });
    });
    donut.addEventListener('keydown', event => { if (event.key === 'Escape') { pointed = pinned = null; show(); } });
  }

  const date = document.getElementById('dashboardDate');
  date.textContent = new Intl.DateTimeFormat('en', {timeZone:'Asia/Amman',month:'short',day:'numeric',weekday:'short'}).format(new Date());
  const search = document.getElementById('transactionSearch');
  const filters = [...document.querySelectorAll('[data-filter]')];
  const rows = [...document.querySelectorAll('.admin-table tbody tr')];
  let active = 'all';
  function filterRows() {
    const query = search.value.trim().toLowerCase();
    rows.forEach(row => { row.hidden = (active !== 'all' && row.dataset.status !== active) || !row.textContent.toLowerCase().includes(query); });
    document.getElementById('emptyTransactions').hidden = rows.some(row => !row.hidden);
  }
  search.addEventListener('input', filterRows);
  filters.forEach(button => button.addEventListener('click', () => {
    active = button.dataset.filter;
    filters.forEach(item => item.setAttribute('aria-pressed', String(item === button)));
    filterRows();
  }));
})();
