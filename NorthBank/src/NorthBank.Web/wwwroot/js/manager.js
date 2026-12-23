// opens the three popups; the forms inside them post to the server (the search box is in admin-management.js)
(() => {
  const add = document.getElementById('addAgentDialog');
  const edit = document.getElementById('editAgentDialog');
  const remove = document.getElementById('deleteAgentDialog');
  document.getElementById('addAgent').addEventListener('click', () => add.showModal());
  add.addEventListener('close', () => add.querySelector('form').reset());   // never leave a typed password in the page
  document.querySelectorAll('[data-edit-agent]').forEach(button => button.addEventListener('click', () => {
    const fields = edit.querySelector('form').elements;
    fields.agentId.value = button.dataset.editAgent;
    fields.fullName.value = button.dataset.name;
    fields.email.value = button.dataset.email;
    edit.showModal();
  }));
  document.querySelectorAll('[data-delete-agent]').forEach(button => button.addEventListener('click', () => {
    remove.querySelector('form').elements.agentId.value = button.dataset.deleteAgent;
    document.getElementById('deleteAgentName').textContent = button.dataset.name;
    remove.showModal();
  }));
  document.querySelectorAll('[data-close-dialog]').forEach(button => button.addEventListener('click', () => button.closest('dialog').close()));
})();
