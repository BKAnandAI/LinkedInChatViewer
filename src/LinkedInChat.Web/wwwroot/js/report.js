// Message analytics (POC-08): day-wise, week-wise, month-wise or custom range over synced messages.
'use strict';

(() => {
  const $ = id => document.getElementById(id);
  const form = $('reportForm');
  const from = $('fromDate');
  const to = $('toDate');
  const customWrap = $('customGranularityWrap');
  const customGranularity = $('customGranularity');
  const account = $('accountSelect');
  const keywordOnly = $('keywordOnly');
  const nf = new Intl.NumberFormat();

  const iso = d => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  const period = () => form.querySelector('input[name="period"]:checked').value;

  function presetDates(p) {
    const today = new Date();
    const start = new Date(today);
    if (p === 'day') start.setDate(today.getDate() - 13);           // last 14 days
    else if (p === 'week') start.setDate(today.getDate() - 7 * 11); // last 12 weeks
    else if (p === 'month') { start.setMonth(today.getMonth() - 11, 1); } // last 12 months
    else return;
    from.value = iso(start);
    to.value = iso(today);
  }

  form.addEventListener('change', e => {
    if (e.target.name === 'period') {
      customWrap.hidden = period() !== 'custom';
      presetDates(period());
    }
  });
  form.addEventListener('submit', e => { e.preventDefault(); run(); });

  presetDates('day');
  loadAccounts();
  run();

  async function loadAccounts() {
    try {
      const accounts = await Api.get('/api/accounts');
      for (const a of accounts) account.append(new Option(a.name, a.id));
    } catch {
      // Account list needs the chat UI APIs; the report still works for all accounts.
    }
  }

  async function run() {
    if (!from.value || !to.value) return;
    const p = period();
    const qs = new URLSearchParams({
      from: from.value,
      to: to.value,
      granularity: p === 'custom' ? customGranularity.value : p,
      keywordOnly: String(keywordOnly.checked)
    });
    if (account.value) qs.set('accountId', account.value);

    try {
      const r = await Api.get(`/api/reports/activity?${qs}`);
      Api.clearError();
      render(r);
    } catch (e) {
      Api.showError(e.message);
    }
  }

  function label(bucket, granularity) {
    const d = new Date(`${bucket.periodStart}T00:00:00`);
    if (granularity === 'month') return d.toLocaleDateString(undefined, { year: 'numeric', month: 'long' });
    if (granularity === 'week') return `Week of ${d.toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' })}`;
    return d.toLocaleDateString(undefined, { weekday: 'short', year: 'numeric', month: 'short', day: 'numeric' });
  }

  function render(r) {
    $('results').hidden = false;
    $('totSent').textContent = nf.format(r.totals.sent);
    $('totReceived').textContent = nf.format(r.totals.received);
    $('totAll').textContent = nf.format(r.totals.total);
    $('ftSent').textContent = nf.format(r.totals.sent);
    $('ftReceived').textContent = nf.format(r.totals.received);
    $('ftAll').textContent = nf.format(r.totals.total);
    const scope = [
      `${r.fromDate} to ${r.toDate}`,
      `time zone ${r.timeZone}`,
      r.accountId ? 'one account' : 'all accounts',
      r.keyword ? `chats mentioning "${r.keyword}"` : 'all chats'
    ];
    $('reportMeta').textContent = scope.join(' · ');

    const rows = r.buckets.map(b => {
      const tr = document.createElement('tr');
      const th = document.createElement('th');
      th.scope = 'row';
      th.textContent = label(b, r.granularity);
      tr.append(th, cell(b.sent), cell(b.received), cell(b.total));
      return tr;
    });
    $('reportBody').replaceChildren(...rows);
    chart(r);
  }

  function cell(n) {
    const td = document.createElement('td');
    td.className = 'num';
    td.textContent = nf.format(n);
    return td;
  }

  // Simple stacked bars built from DOM elements (no inline styles in markup, so the CSP stays strict).
  function chart(r) {
    const box = $('chart');
    const max = Math.max(1, ...r.buckets.map(b => b.total));
    const cols = r.buckets.map(b => {
      const col = document.createElement('div');
      col.className = 'bar';
      col.title = `${label(b, r.granularity)}: ${b.sent} sent, ${b.received} received`;
      const recv = document.createElement('div');
      recv.className = 'bar-recv';
      recv.style.height = `${(b.received / max) * 100}%`;
      const sent = document.createElement('div');
      sent.className = 'bar-sent';
      sent.style.height = `${(b.sent / max) * 100}%`;
      col.append(recv, sent);
      return col;
    });
    box.replaceChildren(...cols);
  }
})();
