// Conversation viewer (POC-01..07). Everything shown comes from our database, filled by the sync Worker; only sending
// goes to Unipile. All server text is rendered with textContent, never innerHTML.
'use strict';

(() => {
  const $ = id => document.getElementById(id);
  const el = {
    account: $('accountSelect'), syncStatus: $('syncStatus'),
    search: $('searchBox'), keywordToggle: $('keywordToggle'), keywordLabel: $('keywordLabel'),
    chatList: $('chatList'), chatStatus: $('chatStatus'), moreChats: $('moreChatsBtn'),
    empty: $('emptyState'), view: $('conversationView'),
    avatar: $('customerAvatar'), initials: $('customerInitials'), name: $('customerName'),
    title: $('customerTitle'), headline: $('customerHeadline'),
    messages: $('messages'), messageList: $('messageList'), older: $('olderBtn'),
    summaryBtn: $('summaryBtn'), summaryPanel: $('summaryPanel'), summaryText: $('summaryText'),
    summaryMeta: $('summaryMeta'), summaryClose: $('summaryClose'),
    composer: $('composer'), text: $('composerText'), send: $('sendBtn'), charCount: $('charCount')
  };

  const state = {
    settings: { keyword: '', keywordFilterEnabledByDefault: true, autoRefreshSeconds: 15, maxMessageLength: 8000, summaryAvailable: false },
    accountId: '',
    accounts: [],
    searchTimer: null,
    chats: [],
    chatCursor: null,
    chatsLoading: false,
    chatsRequest: 0,
    chatId: '',
    messages: new Map(),   // id -> message
    olderCursor: null,
    selectToken: 0,
    refreshTimer: null
  };

  const timeFmt = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });
  const shortFmt = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric' });

  init().catch(e => Api.showError(e.message));

  async function init() {
    state.settings = await Api.get('/api/conversation-settings');
    el.keywordLabel.textContent = state.settings.keyword || '(none)';
    el.keywordToggle.checked = state.settings.keywordFilterEnabledByDefault && !!state.settings.keyword;
    el.keywordToggle.disabled = !state.settings.keyword;
    el.summaryBtn.hidden = !state.settings.summaryAvailable;
    el.text.maxLength = state.settings.maxMessageLength;

    el.account.addEventListener('change', () => selectAccount(el.account.value));
    el.keywordToggle.addEventListener('change', () => selectAccount(state.accountId));
    el.search.addEventListener('input', () => {
      clearTimeout(state.searchTimer);
      state.searchTimer = setTimeout(() => selectAccount(state.accountId), 300);
    });
    el.moreChats.addEventListener('click', () => loadChats(false));
    el.older.addEventListener('click', loadOlder);
    el.composer.addEventListener('submit', e => { e.preventDefault(); send(); });
    el.text.addEventListener('keydown', e => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) { e.preventDefault(); send(); } });
    el.text.addEventListener('input', updateCharCount);
    el.summaryBtn.addEventListener('click', summarize);
    el.summaryClose.addEventListener('click', () => { el.summaryPanel.hidden = true; });
    document.addEventListener('visibilitychange', () => { if (!document.hidden) refreshMessages(); });

    state.accounts = await Api.get('/api/accounts');
    el.account.replaceChildren();
    if (state.accounts.length === 0) {
      el.account.append(new Option('No synced accounts yet', ''));
      el.syncStatus.textContent = 'Start the sync Worker to fill the database.';
      return;
    }
    for (const a of state.accounts) el.account.append(new Option(a.name, a.id));
    setInterval(refreshSyncStatus, 60 * 1000);
    await selectAccount(state.accounts[0].id);
  }

  // How fresh the data is: the UI only shows what the sync Worker has stored.
  function showSyncStatus() {
    const a = state.accounts.find(x => x.id === state.accountId);
    el.syncStatus.classList.toggle('error', !!a?.lastSyncError);
    if (!a) { el.syncStatus.textContent = ''; return; }
    if (a.lastSyncError) {
      el.syncStatus.textContent = `Last sync failed: ${a.lastSyncError}`;
      return;
    }
    el.syncStatus.textContent = a.lastSyncAt ? `Last synced ${ago(new Date(a.lastSyncAt))}` : 'Not synced yet';
    el.syncStatus.title = a.lastSyncAt ? timeFmt.format(new Date(a.lastSyncAt)) : '';
  }

  async function refreshSyncStatus() {
    if (document.hidden) return;
    try {
      state.accounts = await Api.get('/api/accounts');
      showSyncStatus();
    } catch {
      // Silent: the next tick retries.
    }
  }

  function ago(date) {
    const minutes = Math.round((Date.now() - date.getTime()) / 60000);
    if (minutes < 1) return 'just now';
    if (minutes < 60) return `${minutes} min ago`;
    const hours = Math.round(minutes / 60);
    return hours < 24 ? `${hours} h ago` : timeFmt.format(date);
  }

  async function selectAccount(accountId) {
    state.accountId = accountId;
    state.chats = [];
    state.chatCursor = null;
    closeConversation();
    showSyncStatus();
    renderChats();
    if (accountId) await loadChats(true);
  }

  // A new list (first = true) always starts a request and makes older ones stale; "load more" waits its turn.
  async function loadChats(first) {
    if (!state.accountId || (!first && state.chatsLoading)) return;
    const request = ++state.chatsRequest;
    state.chatsLoading = true;
    el.moreChats.disabled = true;
    el.chatStatus.textContent = 'Loading chats…';
    try {
      const qs = new URLSearchParams({ keywordFilter: String(el.keywordToggle.checked) });
      const search = el.search.value.trim();
      if (search) qs.set('q', search);
      if (!first && state.chatCursor) qs.set('cursor', state.chatCursor);
      const page = await Api.get(`/api/accounts/${encodeURIComponent(state.accountId)}/chats?${qs}`);
      if (request !== state.chatsRequest) return;   // the account, search or filter changed meanwhile
      const known = new Set(state.chats.map(c => c.id));
      state.chats.push(...page.items.filter(c => !known.has(c.id)));
      state.chatCursor = page.cursor;
      Api.clearError();
    } catch (e) {
      if (request === state.chatsRequest) Api.showError(e.message);
    } finally {
      if (request === state.chatsRequest) {
        state.chatsLoading = false;
        el.moreChats.disabled = false;
        renderChats();
      }
    }
  }

  function renderChats() {
    el.chatList.replaceChildren(...state.chats.map(chatItem));
    el.moreChats.hidden = !state.chatCursor;
    if (state.chatsLoading) return;
    el.chatStatus.textContent = state.chats.length === 0
      ? 'No chats found.'
      : `${state.chats.length}${state.chatCursor ? '+' : ''} chats`;
  }

  function chatItem(chat) {
    const li = document.createElement('li');
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'chat-item' + (chat.id === state.chatId ? ' selected' : '');
    btn.setAttribute('aria-pressed', String(chat.id === state.chatId));
    btn.addEventListener('click', () => openConversation(chat));

    btn.append(avatar(chat.customerName, chat.customerPictureUrl, 'avatar'));
    const body = document.createElement('div');
    body.className = 'chat-item-body';
    const top = document.createElement('div');
    top.className = 'chat-item-top';
    const name = document.createElement('span');
    name.className = 'chat-name';
    name.textContent = chat.customerName;
    const when = document.createElement('span');
    when.className = 'muted small';
    when.textContent = chat.lastMessageAt ? shortFmt.format(new Date(chat.lastMessageAt)) : '';
    top.append(name, when);
    const sub = document.createElement('div');
    sub.className = 'muted small ellipsis';
    sub.textContent = chat.customerHeadline || '';
    body.append(top, sub);
    btn.append(body);
    li.append(btn);
    return li;
  }

  function avatar(name, url, cls) {
    if (url && Api.isHttps(url)) {
      const img = document.createElement('img');
      img.className = cls;
      img.alt = '';
      img.loading = 'lazy';
      img.referrerPolicy = 'no-referrer';
      img.src = url;
      img.addEventListener('error', () => img.replaceWith(initialsEl(name, cls)));
      return img;
    }
    return initialsEl(name, cls);
  }

  function initialsEl(name, cls) {
    const d = document.createElement('div');
    d.className = `${cls} initials`;
    d.setAttribute('aria-hidden', 'true');
    d.textContent = Api.initials(name);
    return d;
  }

  async function openConversation(chat) {
    const token = ++state.selectToken;
    state.chatId = chat.id;
    state.messages = new Map();
    state.olderCursor = null;
    renderChats();

    el.empty.hidden = true;
    el.view.hidden = false;
    el.summaryPanel.hidden = true;
    el.messageList.replaceChildren();
    el.older.hidden = true;
    el.text.value = '';
    updateCharCount();
    showHeader({ name: chat.customerName, pictureUrl: chat.customerPictureUrl, title: '', company: '', headline: chat.customerHeadline });

    const profile = Api.get(`/api/accounts/${encodeURIComponent(state.accountId)}/chats/${encodeURIComponent(chat.id)}/customer`)
      .then(p => { if (token === state.selectToken) showHeader(p); })
      .catch(() => { /* header keeps the list data */ });

    try {
      const page = await Api.get(`/api/chats/${encodeURIComponent(chat.id)}/messages`);
      if (token !== state.selectToken) return;
      merge(page.items);
      state.olderCursor = page.cursor;
      renderMessages({ scroll: 'bottom' });
    } catch (e) {
      Api.showError(e.message);
    }
    await profile;
    startAutoRefresh();
  }

  function closeConversation() {
    state.selectToken++;
    state.chatId = '';
    stopAutoRefresh();
    el.view.hidden = true;
    el.empty.hidden = false;
  }

  function showHeader(p) {
    el.name.textContent = p.name || 'Unknown contact';
    const parts = [p.title, p.company].filter(Boolean);
    el.title.textContent = parts.join(' · ');
    el.headline.textContent = p.headline && p.headline !== p.title ? p.headline : '';
    if (p.pictureUrl && Api.isHttps(p.pictureUrl)) {
      el.avatar.src = p.pictureUrl;
      el.avatar.referrerPolicy = 'no-referrer';
      el.avatar.hidden = false;
      el.initials.hidden = true;
      el.avatar.onerror = () => { el.avatar.hidden = true; el.initials.hidden = false; };
    } else {
      el.avatar.hidden = true;
      el.initials.hidden = false;
    }
    el.initials.textContent = Api.initials(p.name);
  }

  function merge(items) {
    let added = 0;
    for (const m of items) {
      if (!state.messages.has(m.id)) added++;
      state.messages.set(m.id, m);
      // A stored copy of a message we sent replaces its pending bubble.
      if (m.isSender) {
        for (const [id, p] of state.messages) {
          if (p.pending && p.text === m.text && new Date(m.sentAt) >= new Date(p.sentAt) - 5 * 60 * 1000) {
            state.messages.delete(id);
            break;
          }
        }
      }
    }
    return added;
  }

  // Sent, but the sync has not stored it yet (LinkedIn can take a moment): show it until the stored copy arrives.
  function addPendingIfMissing(text, sentAt) {
    const stored = [...state.messages.values()].some(m =>
      !m.pending && m.isSender && m.text === text && new Date(m.sentAt) >= sentAt - 5 * 60 * 1000);
    if (stored) return;
    const id = `pending-${sentAt}`;
    state.messages.set(id, { id, isSender: true, text, sentAt: new Date(sentAt).toISOString(), pending: true });
  }

  function renderMessages({ scroll }) {
    const box = el.messages;
    const prevHeight = box.scrollHeight;
    const prevTop = box.scrollTop;
    const sorted = [...state.messages.values()].sort((a, b) => new Date(a.sentAt) - new Date(b.sentAt));

    const nodes = [];
    let lastDay = '';
    for (const m of sorted) {
      const d = new Date(m.sentAt);
      const day = d.toDateString();
      if (day !== lastDay) {
        const sep = document.createElement('li');
        sep.className = 'day-sep';
        sep.textContent = d.toLocaleDateString(undefined, { weekday: 'short', year: 'numeric', month: 'short', day: 'numeric' });
        nodes.push(sep);
        lastDay = day;
      }
      const li = document.createElement('li');
      li.className = `bubble ${m.isSender ? 'out' : 'in'}${m.pending ? ' pending' : ''}`;
      const text = document.createElement('div');
      text.className = 'bubble-text';
      text.textContent = m.text ?? '';
      if (!m.text) { text.textContent = '(attachment or non-text message)'; text.classList.add('muted'); }
      const meta = document.createElement('div');
      meta.className = 'bubble-meta';
      meta.textContent = m.pending
        ? `You · ${timeFmt.format(d)} · sent, waiting for sync`
        : `${m.isSender ? 'You' : 'Customer'} · ${timeFmt.format(d)}`;
      li.append(text, meta);
      nodes.push(li);
    }
    el.messageList.replaceChildren(...nodes);
    el.older.hidden = !state.olderCursor;

    if (scroll === 'bottom') box.scrollTop = box.scrollHeight;
    else if (scroll === 'keep-top') box.scrollTop = box.scrollHeight - prevHeight + prevTop;
  }

  async function loadOlder() {
    if (!state.olderCursor) return;
    const token = state.selectToken;
    el.older.disabled = true;
    try {
      const page = await Api.get(`/api/chats/${encodeURIComponent(state.chatId)}/messages?cursor=${encodeURIComponent(state.olderCursor)}`);
      if (token !== state.selectToken) return;
      merge(page.items);
      state.olderCursor = page.cursor;
      renderMessages({ scroll: 'keep-top' });
    } catch (e) {
      Api.showError(e.message);
    } finally {
      el.older.disabled = false;
    }
  }

  async function refreshMessages() {
    if (!state.chatId || document.hidden) return;
    const token = state.selectToken;
    try {
      const page = await Api.get(`/api/chats/${encodeURIComponent(state.chatId)}/messages`);
      if (token !== state.selectToken) return;
      const box = el.messages;
      const nearBottom = box.scrollHeight - box.scrollTop - box.clientHeight < 80;
      if (merge(page.items) > 0) renderMessages({ scroll: nearBottom ? 'bottom' : 'none' });
    } catch {
      // Silent: the next tick retries. Errors on user actions are still shown.
    }
  }

  function startAutoRefresh() {
    stopAutoRefresh();
    const seconds = Math.max(5, state.settings.autoRefreshSeconds || 15);
    state.refreshTimer = setInterval(refreshMessages, seconds * 1000);
  }

  function stopAutoRefresh() {
    if (state.refreshTimer) clearInterval(state.refreshTimer);
    state.refreshTimer = null;
  }

  function updateCharCount() {
    const n = el.text.value.length;
    el.charCount.textContent = n > 0 ? `${n} / ${state.settings.maxMessageLength}` : '';
  }

  async function send() {
    const text = el.text.value.trim();
    if (!text || !state.chatId || el.send.disabled) return;
    el.send.disabled = true;
    el.text.readOnly = true;
    const token = state.selectToken;
    try {
      const sentAt = Date.now();
      await Api.post(`/api/chats/${encodeURIComponent(state.chatId)}/messages`, { accountId: state.accountId, text });
      el.text.value = '';
      updateCharCount();
      Api.clearError();
      await refreshMessages();
      if (token !== state.selectToken) return;
      addPendingIfMissing(text, sentAt);
      renderMessages({ scroll: 'bottom' });
    } catch (e) {
      // Not retried automatically: the message may or may not have been delivered.
      Api.showError(`Message not confirmed: ${e.message} Check the conversation before sending again.`);
    } finally {
      el.send.disabled = false;
      el.text.readOnly = false;
      el.text.focus();
    }
  }

  async function summarize() {
    if (!state.chatId) return;
    const token = state.selectToken;
    el.summaryBtn.disabled = true;
    el.summaryPanel.hidden = false;
    el.summaryMeta.textContent = '';
    el.summaryText.textContent = 'Summarising…';
    try {
      const s = await Api.post(`/api/chats/${encodeURIComponent(state.chatId)}/summary`);
      if (token !== state.selectToken) return;
      el.summaryText.textContent = s.summary;
      el.summaryMeta.textContent = `${s.messagesUsed} messages · ${timeFmt.format(new Date(s.generatedAt))} · AI-generated, check before relying on it`;
    } catch (e) {
      if (token === state.selectToken) el.summaryText.textContent = e.message;
    } finally {
      el.summaryBtn.disabled = false;
    }
  }
})();
