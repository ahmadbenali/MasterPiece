(() => {
  const toast = document.getElementById('toast');
  const show = message => {
    if (!toast) return;
    toast.textContent = message;
    toast.hidden = false;
    clearTimeout(show.timer);
    show.timer = setTimeout(() => { toast.hidden = true; }, 3500);
  };
  document.querySelectorAll('[data-security-pref]').forEach(form => form.addEventListener('submit', event => {
    event.preventDefault();
    const data = new FormData(form);
    if (form.dataset.securityPref === 'primary-device') {
      show(data.get('smsAlerts') ? data.get('primaryDevice') + ' is your primary device. Login alerts will be sent by SMS.' : data.get('primaryDevice') + ' is your primary device. SMS login alerts are off.');
    } else {
      const daily = Number(data.get('dailyLimit'));
      const single = Number(data.get('perTransfer'));
      if (single > daily) { show('Per-transfer limit cannot be higher than the daily limit.'); return; }
      show('Limits saved: $' + daily.toLocaleString() + ' per day, $' + single.toLocaleString() + ' per transfer.');
    }
  }));
})();
