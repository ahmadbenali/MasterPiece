(() => {
  const key = 'northbank-preview-transfer';
  let data;
  try { data = JSON.parse(sessionStorage.getItem(key)); } catch {}
  const form = document.getElementById('transferForm');
  if (form) {
    const review = document.getElementById('transferReviewPopup');
    ['closeTransferReview','editTransferDetails'].forEach(id => {
      document.getElementById(id).addEventListener('click', () => review.close());
    });
    document.getElementById('confirmTransferSend').addEventListener('click', event => {
      event.currentTarget.disabled = true;   // one click only; the server also refuses a second send
      form.submit();   // submit() skips the submit handler below, so the popup does not open again
    });
    form.addEventListener('submit', event => {
      event.preventDefault();
      const recipient = form.elements.recipient;
      const bank = form.elements.bank;
      const destination = form.elements.destination;
      recipient.setCustomValidity(recipient.value.trim() ? '' : 'Enter the recipient name.');
      bank.setCustomValidity(bank.value.trim() ? '' : 'Enter the bank name.');
      destination.setCustomValidity(/^[A-Za-z0-9 -]{6,34}$/.test(destination.value.trim()) ? '' : 'Enter an account number or IBAN using letters and numbers.');
      if (!form.reportValidity()) return;
      const values = Object.fromEntries(new FormData(form));
      Object.keys(values).forEach(name => values[name] = values[name].trim());
      const summary = document.getElementById('popupTransferSummary');
      summary.replaceChildren();
      const money = new Intl.NumberFormat('en-US',{style:'currency',currency:'USD'}).format(Number(values.amount));
      [['Recipient',values.recipient],['Bank',values.bank],['Account / IBAN',values.destination],['From',values.source],['For',form.elements.categoryId.selectedOptions[0].text],['Amount',money],['Fee','$0.00'],['Total',money]].forEach(([label,value]) => {
        const row = document.createElement('div');
        const dt = document.createElement('dt'); dt.textContent = label;
        const dd = document.createElement('dd'); dd.textContent = value;
        row.append(dt,dd); summary.append(row);
      });
      document.getElementById('transferReviewError').textContent = '';
      review.showModal();
    });
    // a known recipient gets the category from last time, until the customer chooses one
    const category = form.elements.categoryId;
    const last = JSON.parse(category.dataset.last);
    let chosen = category.value !== '';
    category.addEventListener('change', () => chosen = true);
    form.elements.destination.addEventListener('change', event => {
      if (!chosen) category.value = last[event.target.value.replace(/[ -]/g, '').toUpperCase()] ?? '';
    });
    form.addEventListener('input', event => event.target.setCustomValidity?.(''));
    const successPopup = document.getElementById('transferSuccessPopup');   // only after a sent transfer (TempData)
    if (successPopup) {
      document.getElementById('closeTransferSuccess').addEventListener('click', () => successPopup.close());
      successPopup.showModal();
    }
    const errorPopup = document.getElementById('transferErrorPopup');   // only on the page when the server refused the transfer
    if (errorPopup) {
      document.getElementById('closeTransferError').addEventListener('click', () => errorPopup.close());
      errorPopup.showModal();
    }
    return;
  }
  const summary = document.getElementById('transferSummary');
  const tracking = document.getElementById('transferTracking');
  if (!summary && !tracking) return;
  if (!data || !data.recipient || !data.destination || !Number.isFinite(Number(data.amount)) || Number(data.amount) <= 0) {
    location.replace('/customer/transfer');
    return;
  }
  const money = new Intl.NumberFormat('en-US',{style:'currency',currency:'USD'}).format(Number(data.amount));
  if (summary) {
    const entries = [['Recipient',data.recipient],['Recipient bank',data.bank],['Account / IBAN',data.destination],['From',data.source],['Amount',money],['Fee','$0.00'],['Total',money]];
    entries.forEach(([label,value]) => {
      const row = document.createElement('div');
      const dt = document.createElement('dt'); dt.textContent = label;
      const dd = document.createElement('dd'); dd.textContent = value;
      row.append(dt,dd); summary.append(row);
    });
  }
  if (tracking) {
    document.getElementById('transferReceipt').textContent = `${money} to ${data.recipient} · ${data.bank}`;
    document.getElementById('trackingDescription').textContent = `${money} → ${data.recipient}`;
    document.getElementById('openTracking').addEventListener('click', () => tracking.showModal());
    ['closeTracking','doneTracking'].forEach(id => document.getElementById(id).addEventListener('click', () => tracking.close()));
    tracking.showModal();
  }
})();
