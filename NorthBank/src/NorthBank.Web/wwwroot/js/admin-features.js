// Decision desk: the button says what will happen, so a wrong choice is seen before it is sent
document.getElementById('decisionForm')?.addEventListener('change', event => {
  if (event.target.name === 'decision') event.currentTarget.querySelector('button[type=submit]').textContent = event.target.dataset.button;
});
(() => {
  document.getElementById('confirmationFilter')?.addEventListener('change', event => {
    const rows = [...document.querySelectorAll('[data-response]')];
    rows.forEach(row => row.hidden = event.target.value !== 'all' && row.dataset.response !== event.target.value);
    document.getElementById('confirmationEmpty').hidden = rows.some(row => !row.hidden);
  });
  const form = document.getElementById('fraudRulesForm');
  if (!form) return;
  // the first submit opens the popup; "Save rules" inside it really sends the form
  const dialog = document.getElementById('ruleReviewDialog');
  const reason = form.elements.reason;
  form.addEventListener('submit', event => {
    if (event.submitter?.id === 'confirmRuleChanges') return;
    event.preventDefault();
    if (!reason.value.trim()) { reason.setCustomValidity('Explain the reason for this change.'); form.reportValidity(); return; }
    const lines = [...form.querySelectorAll('[data-rule]')]
      .filter(input => Number(input.value) !== Number(input.defaultValue))
      .map(input => `${input.dataset.rule}: ${input.defaultValue} → ${input.value}`);
    document.getElementById('confirmRuleChanges').hidden = lines.length === 0;
    document.getElementById('ruleReviewCopy').replaceChildren(...(lines.length ? lines : ['No limit was changed.']).map(line => {
      const p = document.createElement('p');
      p.textContent = line;
      return p;
    }));
    dialog.showModal();
  });
  reason.addEventListener('input', () => reason.setCustomValidity(''));
  document.getElementById('cancelRuleChanges').addEventListener('click', () => dialog.close());
})();
