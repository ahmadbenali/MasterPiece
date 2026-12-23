(() => {
  const chart = document.querySelector('.line-chart');
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  chart?.querySelectorAll('path[stroke]').forEach(path => {
    path.setAttribute('pathLength', '1');
    path.setAttribute('stroke-linecap', 'round');
    path.setAttribute('stroke-linejoin', 'round');
  });
  function revealChart() {
    if (reducedMotion.matches || !chart) return;
    chart.getAnimations({subtree:true}).forEach(animation => animation.cancel());
    chart.querySelectorAll('path[stroke]').forEach((path, index) => {
      path.animate([
        {strokeDasharray:'1',strokeDashoffset:'1',opacity:0},
        {strokeDasharray:'1',strokeDashoffset:'0',opacity:1}
      ], {duration:1200,delay:250 + index * 90,easing:'cubic-bezier(.22,1,.36,1)',fill:'backwards'});
    });
    document.getElementById('trendArea')?.animate([{opacity:0},{opacity:1}], {duration:900,delay:500,fill:'backwards'});
  }
  revealChart();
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
