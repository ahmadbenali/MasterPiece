(() => {
  const input = document.getElementById('atmPlaceSearch');
  const status = document.getElementById('atmSearchStatus');
  const list = document.getElementById('atmList');
  const rows = [...list.querySelectorAll('[data-lat]')];
  if (rows.length === 0) return;   // a manager deleted every location
  const more = document.getElementById('atmMore');
  const shortList = 3;   // without a search, show only this many
  let showAll = false;

  function show(row) {
    const lat = Number(row.dataset.lat);
    const lon = Number(row.dataset.lon);
    const box = [lon - .008, lat - .006, lon + .008, lat + .006].map(n => n.toFixed(6)).join(',');
    // a new iframe, not a new src: changing src would fill the Back button with maps
    const old = document.getElementById('atmMap');
    const map = old.cloneNode();
    map.src = `https://www.openstreetmap.org/export/embed.html?bbox=${box}&layer=mapnik&marker=${lat},${lon}`;
    map.title = `Map: ${row.dataset.name}`;
    old.replaceWith(map);
    document.getElementById('atmMapCaption').textContent = `On the map: ${row.dataset.name}`;
  }

  function search() {
    const terms = input.value.trim().toLowerCase().split(/\s+/).filter(Boolean);
    const matches = rows.filter(row => {
      const text = row.textContent.toLowerCase();
      return terms.every(term => text.includes(term));
    });
    const visible = terms.length || showAll ? matches : matches.slice(0, shortList);
    rows.forEach(row => { row.hidden = !visible.includes(row); });
    more.hidden = terms.length > 0 || rows.length <= shortList;
    more.textContent = showAll ? 'Show fewer' : `Show all ${rows.length} locations`;
    more.setAttribute('aria-expanded', String(showAll));
    status.textContent = matches.length
      ? `${matches.length} location${matches.length === 1 ? '' : 's'}.`
      : 'No location matches. Try Amman or Irbid.';
  }

  // straight-line distance in km (haversine)
  function distance(lat1, lon1, lat2, lon2) {
    const rad = Math.PI / 180;
    const a = Math.sin((lat2 - lat1) * rad / 2) ** 2
      + Math.cos(lat1 * rad) * Math.cos(lat2 * rad) * Math.sin((lon2 - lon1) * rad / 2) ** 2;
    return 12742 * Math.asin(Math.sqrt(a));
  }

  document.getElementById('atmNearMe').addEventListener('click', () => {
    if (!navigator.geolocation) { status.textContent = 'This browser cannot share a location. Search by city instead.'; return; }
    status.textContent = 'Finding your location…';
    navigator.geolocation.getCurrentPosition(({ coords }) => {
      const km = row => distance(coords.latitude, coords.longitude, Number(row.dataset.lat), Number(row.dataset.lon));
      rows.sort((a, b) => km(a) - km(b));
      rows.forEach(row => { row.querySelector('[data-distance]').textContent = ` · ${km(row).toFixed(1)} km`; });
      list.append(...rows);
      input.value = '';
      showAll = false;
      search();   // after sorting, so the short list holds the nearest
      show(rows[0]);
      status.textContent = `Nearest: ${rows[0].dataset.name}. Distances are in a straight line.`;
    }, () => { status.textContent = 'We could not get your location. Search by city instead.'; }, { timeout: 10000 });
  });

  document.getElementById('atmSearchForm').addEventListener('submit', event => {
    event.preventDefault();
    const first = rows.find(row => !row.hidden);   // on Enter only: a new map for every key press is too much
    if (first) show(first);
  });
  input.addEventListener('input', search);
  more.addEventListener('click', () => { showAll = !showAll; search(); });
  list.addEventListener('click', event => {
    if (!event.target.closest('.atm-show')) return;
    show(event.target.closest('[data-lat]'));
    document.getElementById('atmMap').scrollIntoView({ block: 'nearest' });
  });
  search();
  if (rows.length) show(rows[0]);
})();
