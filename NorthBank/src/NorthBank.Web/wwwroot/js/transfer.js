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
    const pinForm = document.getElementById('transferPinForm');
    const pin = document.getElementById('transferPin');
    const clearPin = () => {
      pin.value = '';
      pin.dispatchEvent(new Event('input'));   // pin-input.js empties the boxes
    };
    const showStep = step => {   // 'review' or 'pin', in the same popup
      const onPin = step === 'pin';
      document.getElementById('transferReviewStep').hidden = onPin;
      pinForm.hidden = !onPin;
      document.getElementById('transferReviewTitle').textContent = onPin ? 'Enter your PIN' : 'Review your transfer';
      const reviewMark = document.getElementById('reviewStepMark');
      const pinMark = document.getElementById('pinStepMark');
      reviewMark.className = onPin ? 'complete' : 'current';
      pinMark.className = onPin ? 'current' : '';
      reviewMark.firstElementChild.textContent = onPin ? '✓' : '2';
      (onPin ? reviewMark : pinMark).removeAttribute('aria-current');
      (onPin ? pinMark : reviewMark).setAttribute('aria-current', 'step');
      clearPin();
      if (onPin) pin.focus();
    };
    document.getElementById('continueToPin').addEventListener('click', () => showStep('pin'));
    document.getElementById('backToReview').addEventListener('click', () => showStep('review'));
    review.addEventListener('close', clearPin);
    pinForm.addEventListener('submit', event => {   // the browser already checked that the PIN is 4 numbers
      event.preventDefault();
      document.getElementById('confirmTransferSend').disabled = true;   // one click only; the server also refuses a second send
      form.elements.pin.value = pin.value;
      form.submit();   // submit() skips the submit handler below, so the popup does not open again
      form.elements.pin.value = pin.value = '';   // already sent; do not leave the PIN in the page
    });
    form.addEventListener('submit', event => {
      event.preventDefault();
      const recipient = form.elements.recipient;
      const bank = form.elements.bank;
      const destination = form.elements.destination;
      recipient.setCustomValidity(recipient.value.trim() ? '' : 'Enter the recipient name.');
      bank.setCustomValidity(bank.value.trim() ? '' : 'Enter the bank name.');
      destination.setCustomValidity(/^(?:[ -]*[A-Za-z0-9]){6,34}[ -]*$/.test(destination.value.trim()) ? '' : 'Enter an account number or IBAN using letters and numbers.');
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
      document.getElementById('transferPinSummary').textContent = `${money} to ${values.recipient}`;
      showStep('review');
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
    // a favorite fills everything except the amount
    document.querySelectorAll('[data-quick-send]').forEach(button => button.addEventListener('click', () => {
      ['recipient', 'bank', 'destination'].forEach(name => form.elements[name].setCustomValidity(''));
      form.elements.recipient.value = button.dataset.name;
      form.elements.bank.value = button.dataset.bank;
      form.elements.destination.value = button.dataset.destination;
      category.value = last[button.dataset.destination] ?? '';
      chosen = false;
      form.elements.amount.focus();
    }));
    // "Request money": a person fills in the account number, and one click sends the request once
    const request = document.getElementById('requestForm');
    document.querySelectorAll('[data-quick-request]').forEach(button => button.addEventListener('click', () => {
      request.elements.account.value = button.dataset.quickRequest;
      request.elements.amount.focus();
    }));
    request.addEventListener('submit', () => request.querySelector('[type="submit"]').disabled = true);
    // "Add favorite": one popup for Quick send and Quick request; only NorthBank customers can be asked for money
    const favorites = document.getElementById('favoriteDialog');
    document.querySelectorAll('[data-add-favorite]').forEach(button => button.addEventListener('click', () => {
      const asking = button.dataset.addFavorite === 'request';
      favorites.querySelectorAll('[data-can-be-asked]').forEach(row => {
        row.hidden = asking && row.dataset.canBeAsked === 'false';
        row.querySelector('form').action = '/customer/setfavorite' + (asking ? '#request' : '');   // the page opens again at the same card
      });
      favorites.showModal();
    }));
    favorites.querySelector('.close-dialog').addEventListener('click', () => favorites.close());
    favorites.addEventListener('click', event => { if (event.target === favorites) favorites.close(); });   // outside the popup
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
