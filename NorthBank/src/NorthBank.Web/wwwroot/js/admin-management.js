(() => {
  function filter(section) {
    const query = section.querySelector('[data-management-search]').value.trim().toLowerCase();
    const rows = [...section.querySelectorAll('tbody tr')];
    rows.forEach(row => row.hidden = !row.textContent.toLowerCase().includes(query));
    section.querySelector('[data-management-empty]').hidden = rows.some(row => !row.hidden);
  }
  document.querySelectorAll('[data-management-search]').forEach(input => input.addEventListener('input', () => filter(input.closest('[data-management-section]'))));
})();
