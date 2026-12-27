// A long list shows its first 5 rows. "Show more" moves the whole list into a popup, so its buttons and forms keep working there,
// and closing the popup moves it back. A list that has its own pages (History) has data-all-rows and stays as it is.
(() => {
  const shortest = 5;
  const lists = document.querySelectorAll('.wise-table:not([data-all-rows]) tbody, .admin-table tbody, .notification-list, .case-notes, [data-short-list]');
  if (lists.length === 0) return;

  const dialog = document.createElement('dialog');
  dialog.className = 'preview-dialog short-list-dialog';
  dialog.setAttribute('aria-labelledby', 'shortListTitle');
  dialog.innerHTML = '<div class="short-list-heading"><h2 id="shortListTitle"></h2><button type="button" class="close-dialog" aria-label="Close">×</button></div><div class="short-list-body" tabindex="0" role="group" aria-labelledby="shortListTitle"></div>';
  document.body.append(dialog);
  const body = dialog.querySelector('.short-list-body');
  const place = document.createComment('the list is in the popup');

  function putBack() {
    if (place.isConnected && body.firstChild) place.replaceWith(body.firstChild);
  }
  function close() {
    dialog.close();
    putBack();
  }
  dialog.addEventListener('close', putBack);   // the Escape key
  dialog.querySelector('.close-dialog').addEventListener('click', close);
  dialog.addEventListener('click', event => { if (event.target === dialog) close(); });   // outside the popup
  // "Quick send" and "Quick request" fill in the form behind the popup, so the popup closes before that button does its work
  dialog.addEventListener('click', event => { if (event.target.closest('[data-quick-send], [data-quick-request]')) close(); }, true);

  lists.forEach(list => {
    if (list.children.length <= shortest) return;
    const block = list.closest('.table-scroll') ?? list.closest('table') ?? list;
    const more = document.createElement('button');
    more.type = 'button';
    more.className = 'btn-wise btn-outline show-more';
    more.setAttribute('aria-haspopup', 'dialog');
    block.after(more);

    // a search box or a filter hides rows with "hidden"; the 5 are counted from the rows that are left
    function shorten() {
      const rows = [...list.children].filter(row => !row.hidden);
      [...list.children].forEach(row => row.classList.remove('is-extra'));
      rows.slice(shortest).forEach(row => row.classList.add('is-extra'));
      more.hidden = rows.length <= shortest;
      more.textContent = `Show more (${rows.length - shortest})`;
    }
    new MutationObserver(shorten).observe(list, { attributes: true, attributeFilter: ['hidden'], subtree: true });
    shorten();

    more.addEventListener('click', () => {
      putBack();
      dialog.querySelector('h2').textContent = list.dataset.shortList || block.closest('section')?.querySelector('h2')?.textContent || 'All';
      block.replaceWith(place);
      body.append(block);
      dialog.showModal();
      body.scrollTop = 0;
    });
  });
})();
