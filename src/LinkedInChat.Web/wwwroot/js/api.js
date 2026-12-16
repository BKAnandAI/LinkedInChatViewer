// Shared helpers for the chat and report pages. No framework, no third-party scripts.
'use strict';

window.Api = (() => {
  async function request(method, url, body) {
    const init = { method, headers: { Accept: 'application/json' } };
    if (body !== undefined) {
      init.headers['Content-Type'] = 'application/json';
      init.body = JSON.stringify(body);
    }
    let res;
    try {
      res = await fetch(url, init);
    } catch {
      throw new Error('Cannot reach the server. Is the app running?');
    }
    const text = await res.text();
    const data = text ? safeJson(text) : null;
    if (!res.ok) {
      if (res.status === 404 && url.startsWith('/api/') && !data) {
        throw new Error('This feature is turned off. Set ChatUi:Enabled to true (it is on in Development).');
      }
      const msg = (data && (data.detail || data.title)) || `Request failed (${res.status}).`;
      const err = new Error(msg);
      err.status = res.status;
      throw err;
    }
    return data;
  }

  function safeJson(text) {
    try { return JSON.parse(text); } catch { return null; }
  }

  const banner = () => document.getElementById('banner');

  function showError(message) {
    const b = banner();
    if (!b) return;
    b.textContent = message;
    b.hidden = false;
    clearTimeout(showError.timer);
    showError.timer = setTimeout(() => { b.hidden = true; }, 8000);
  }

  function clearError() {
    const b = banner();
    if (b) b.hidden = true;
  }

  function initials(name) {
    return (name || '?').split(/\s+/).filter(Boolean).slice(0, 2).map(p => p[0].toUpperCase()).join('') || '?';
  }

  function isHttps(url) {
    try { return new URL(url).protocol === 'https:'; } catch { return false; }
  }

  return {
    get: url => request('GET', url),
    post: (url, body) => request('POST', url, body ?? {}),
    showError,
    clearError,
    initials,
    isHttps
  };
})();
