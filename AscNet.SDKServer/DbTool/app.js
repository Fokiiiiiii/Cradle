'use strict';
(() => {
  const ja = {
    title: 'データ管理', needToken: 'このページを開くには、起動ツールの「データ管理」ボタンを使ってください。',
    tokenHelp: '手動で開く場合は、サーバーの記録に表示されたフォルダの dbtool-token ファイルの1行目を貼り付けてください。',
    open: '開く', tabPlayers: 'プレイヤー', tabData: 'データ', tabBackups: 'バックアップ', tabHistory: '変更履歴',
    account: 'アカウント', name: '名前', search: '検索', new: '新規', moveData: 'データの移動',
    moveHelp: '書き出したファイルは PC 版と Android 版のどちらでも読み込めます。読み込む前に今のデータは自動でバックアップされます。',
    export: 'ファイルに書き出す', import: 'ファイルから読み込む', saved: 'この端末のバックアップ', backupNow: '今すぐバックアップ',
    when: '日時', kind: '種類', size: 'サイズ', change: '変更', target: '対象', close: '閉じる', save: '保存', delete: '削除',
    profile: 'プロフィール', items: '所持品', characters: 'キャラ', restore: '戻す', undo: '元に戻す', undone: '元に戻し済み',
    online: n => `ゲームに ${n} 人が接続中です。変更するにはゲームを閉じてください。`,
    restart: 'データを入れ替えました。サーバーを再起動するまでゲームには入れません。',
    docs: n => `${n} 件`, noDocs: '見つかりませんでした。', newTitle: c => `${c} に追加`,
    confirmDelete: 'この項目を削除しますか？「変更履歴」から元に戻せます。',
    confirmImport: n => `「${n}」を読み込みますか？\n今のデータは全部入れ替わります（先に自動でバックアップします）。`,
    confirmRestore: n => `バックアップ「${n}」に戻しますか？\n今のデータは先に自動でバックアップします。`,
    confirmDeleteBackup: n => `バックアップ「${n}」を削除しますか？元に戻せません。`,
    imported: r => `読み込みました（${r.documents} 件）。サーバーを再起動してください。${r.backup ? `\n前のデータ: ${r.backup}` : ''}`,
    working: '処理中…', done: '完了しました。', reasons: { manual: '手動', 'before-import': '読み込み前の自動', export: '書き出し' },
    actions: { insert: '追加', update: '変更', delete: '削除', undo: '元に戻す' },
    errors: {
      'game-online': 'ゲームが接続中です。ゲームを閉じてからもう一度試してください。',
      'restart-required': 'サーバーを再起動してから続けてください。',
      'bad-json': '書き方が正しくありません: ', 'invalid-archive': 'このファイルは読み込めません: ',
      'changed-since': 'その後にまた変更されています。新しい変更から順に戻してください。',
      'id-changed': '_id は変更できません。', forbidden: '開き直してください（サーバーが再起動しました）。',
      network: 'サーバーに接続できません。サーバーが起動しているか確認してください。',
    },
  };
  const en = {
    title: 'Data', needToken: 'Open this page with the launcher\'s Data button.',
    tokenHelp: 'To open it by hand, paste the first line of the dbtool-token file in the folder the server log names.',
    open: 'Open', tabPlayers: 'Players', tabData: 'Data', tabBackups: 'Backups', tabHistory: 'History',
    account: 'Account', name: 'Name', search: 'Search', new: 'New', moveData: 'Move your data',
    moveHelp: 'An exported file loads on both the PC and Android servers. Loading one backs up the current data first.',
    export: 'Export to a file', import: 'Load from a file', saved: 'Backups on this device', backupNow: 'Back up now',
    when: 'When', kind: 'Kind', size: 'Size', change: 'Change', target: 'Target', close: 'Close', save: 'Save', delete: 'Delete',
    profile: 'Profile', items: 'Items', characters: 'Characters', restore: 'Restore', undo: 'Undo', undone: 'Undone',
    online: n => `${n} game connection(s) open. Close the game to make changes.`,
    restart: 'The data was replaced. The game stays closed until the server restarts.',
    docs: n => `${n} found`, noDocs: 'Nothing found.', newTitle: c => `New in ${c}`,
    confirmDelete: 'Delete this entry? You can undo it from History.',
    confirmImport: n => `Load "${n}"?\nAll current data will be replaced (it is backed up first).`,
    confirmRestore: n => `Restore backup "${n}"?\nThe current data is backed up first.`,
    confirmDeleteBackup: n => `Delete backup "${n}"? This cannot be undone.`,
    imported: r => `Loaded ${r.documents} entries. Restart the server.${r.backup ? `\nPrevious data: ${r.backup}` : ''}`,
    working: 'Working…', done: 'Done.', reasons: { manual: 'Manual', 'before-import': 'Automatic, before loading', export: 'Export' },
    actions: { insert: 'Added', update: 'Changed', delete: 'Deleted', undo: 'Undo' },
    errors: {
      'game-online': 'The game is connected. Close it and try again.', 'restart-required': 'Restart the server first.',
      'bad-json': 'Not valid JSON: ', 'invalid-archive': 'This file cannot be loaded: ',
      'changed-since': 'It changed again afterwards; undo the newer change first.', 'id-changed': '_id cannot change.',
      forbidden: 'Open the page again (the server restarted).', network: 'Cannot reach the server. Is it running?',
    },
  };
  const T = (navigator.language || '').toLowerCase().startsWith('ja') ? ja : en;
  document.documentElement.lang = T === ja ? 'ja' : 'en';
  document.querySelectorAll('[data-t]').forEach(el => { if (typeof T[el.dataset.t] === 'string') el.textContent = T[el.dataset.t]; });

  const $ = s => document.querySelector(s);
  const host = window.CradleHost;
  let token = sessionStorage.getItem('dbtool-token') || '';
  const hash = new URLSearchParams(location.hash.slice(1));
  if (hash.get('t')) {
    token = hash.get('t');
    sessionStorage.setItem('dbtool-token', token);
    history.replaceState(null, '', location.pathname);
  }

  class ApiError extends Error { constructor(code, message) { super(message); this.code = code; } }

  async function api(method, path, body, raw) {
    let response;
    try {
      response = await fetch('api' + path, {
        method, headers: Object.assign({ Authorization: 'Bearer ' + token }, body && !raw ? { 'Content-Type': 'application/json' } : {}),
        body: raw ? body : body ? JSON.stringify(body) : undefined,
      });
    } catch (e) {
      throw new ApiError('network', T.errors.network);
    }
    if (response.status === 403) { showLogin(); throw new ApiError('forbidden', T.errors.forbidden); }
    if (path.startsWith('/export') && response.ok) return response;
    const data = await response.json().catch(() => ({ ok: false, error: 'network' }));
    if (!data.ok) {
      const known = T.errors[data.error];
      throw new ApiError(data.error, known && known.endsWith(': ') ? known + (data.message || '') : known || data.message || data.error);
    }
    return data;
  }

  function fail(e) { alert(e.message || String(e)); }
  function el(tag, attrs, ...children) {
    const node = document.createElement(tag);
    for (const [k, v] of Object.entries(attrs || {})) {
      if (k === 'onclick') node.addEventListener('click', v); else if (k === 'class') node.className = v; else node.setAttribute(k, v);
    }
    for (const c of children) node.append(c instanceof Node ? c : document.createTextNode(c == null ? '' : String(c)));
    return node;
  }
  const bytes = n => n < 1024 ? `${n} B` : n < 1048576 ? `${(n / 1024).toFixed(1)} KB` : `${(n / 1048576).toFixed(1)} MB`;
  const when = iso => new Date(iso).toLocaleString();

  function showLogin() {
    $('#login').hidden = false; $('#tabs').hidden = true;
    document.querySelectorAll('.tab').forEach(t => { t.hidden = true; });
  }
  $('#tokenForm').addEventListener('submit', e => {
    e.preventDefault();
    token = $('#tokenInput').value.trim();
    sessionStorage.setItem('dbtool-token', token);
    start();
  });

  let status = null;
  async function refreshStatus() {
    status = await api('GET', '/status');
    $('#status').textContent = `${status.database} · ${status.platform}`;
    const banner = $('#banner');
    banner.hidden = !(status.sessions > 0 || status.restartRequired);
    banner.textContent = status.restartRequired ? T.restart : status.sessions > 0 ? T.online(status.sessions) : '';
    return status;
  }

  function showTab(name) {
    document.querySelectorAll('.tab').forEach(t => { t.hidden = t.id !== name; });
    document.querySelectorAll('#tabs button').forEach(b => b.classList.toggle('on', b.dataset.tab === name));
    ({ players: loadPlayers, data: loadCollections, backups: loadBackups, history: loadHistory })[name]().catch(fail);
  }
  document.querySelectorAll('#tabs button').forEach(b => b.addEventListener('click', () => showTab(b.dataset.tab)));

  async function loadPlayers() {
    const data = await api('GET', '/players');
    const body = $('#players tbody');
    body.replaceChildren(...data.items.map(p => el('tr', {},
      el('td', {}, p.uid), el('td', {}, p.username), el('td', {}, p.name || '—'), el('td', {}, p.level ?? '—'),
      el('td', { class: 'actions' },
        el('button', { onclick: () => openData('players', { 'player_data.Id': p.uid }) }, T.profile),
        el('button', { onclick: () => openData('inventory', { uid: p.uid }) }, T.items),
        el('button', { onclick: () => openData('characters', { uid: p.uid }) }, T.characters)))));
  }

  let current = { c: null, filter: '', skip: 0, limit: 50 };
  async function loadCollections() {
    await refreshStatus();
    const list = $('#collections');
    list.replaceChildren(...status.collections.map(c => el('li', {},
      el('button', { class: c.name === current.c ? 'on' : '', onclick: () => { current = { c: c.name, filter: '', skip: 0, limit: 50 }; $('#filter').value = ''; loadCollections(); } },
        c.name, el('span', { class: 'muted' }, ` ${c.count}`)))));
    if (current.c) await loadDocs();
  }
  function openData(collection, filter) {
    current = { c: collection, filter: JSON.stringify(filter), skip: 0, limit: 50 };
    $('#filter').value = current.filter;
    showTab('data');
  }
  $('#filterForm').addEventListener('submit', e => {
    e.preventDefault();
    current.filter = $('#filter').value.trim(); current.skip = 0;
    loadDocs().catch(fail);
  });
  $('#prev').addEventListener('click', () => { current.skip = Math.max(0, current.skip - current.limit); loadDocs().catch(fail); });
  $('#next').addEventListener('click', () => { current.skip += current.limit; loadDocs().catch(fail); });

  async function loadDocs() {
    if (!current.c) return;
    const q = new URLSearchParams({ c: current.c, skip: current.skip, limit: current.limit });
    if (current.filter) q.set('filter', current.filter);
    const data = await api('GET', '/docs?' + q);
    $('#docs').replaceChildren(
      el('p', { class: 'muted' }, data.total ? T.docs(data.total) : T.noDocs),
      ...data.items.map(d => el('button', { class: 'doc', onclick: () => openDoc(current.c, d.id).catch(fail) },
        el('code', {}, d.id), ' ', d.summary, el('span', { class: 'muted' }, ` ${bytes(d.bytes)}`))));
    $('#page').textContent = data.total ? `${data.skip + 1}–${Math.min(data.total, data.skip + data.limit)} / ${data.total}` : '';
    $('#prev').disabled = data.skip === 0;
    $('#next').disabled = data.skip + data.limit >= data.total;
  }

  let editing = null;
  async function openDoc(collection, id) {
    const data = await api('GET', '/doc?' + new URLSearchParams({ c: collection, id }));
    editing = { c: collection, id: data.id };
    $('#editorTitle').textContent = `${collection} ${data.id}`;
    $('#editorText').value = data.json;
    $('#editorError').textContent = '';
    $('#deleteDoc').hidden = false;
    $('#editor').showModal();
  }
  $('#newDoc').addEventListener('click', () => {
    if (!current.c) return;
    editing = { c: current.c, id: null };
    $('#editorTitle').textContent = T.newTitle(current.c);
    $('#editorText').value = '{\n  \n}';
    $('#editorError').textContent = '';
    $('#deleteDoc').hidden = true;
    $('#editor').showModal();
  });
  $('#saveDoc').addEventListener('click', async () => {
    $('#editorError').textContent = '';
    try {
      const saved = await api('POST', '/doc', { c: editing.c, id: editing.id, json: $('#editorText').value });
      editing.id = saved.id;
      $('#editorText').value = saved.json;
      $('#deleteDoc').hidden = false;
      $('#editorError').textContent = T.done;
      loadDocs().catch(() => {});
    } catch (e) { $('#editorError').textContent = e.message; }
  });
  $('#deleteDoc').addEventListener('click', async () => {
    if (!editing.id || !confirm(T.confirmDelete)) return;
    try {
      await api('DELETE', '/doc?' + new URLSearchParams({ c: editing.c, id: editing.id }));
      $('#editor').close();
      loadCollections().catch(fail);
    } catch (e) { $('#editorError').textContent = e.message; }
  });

  async function loadBackups() {
    await refreshStatus();
    const data = await api('GET', '/backups');
    $('#backups tbody').replaceChildren(...data.items.map(b => el('tr', {},
      el('td', {}, when(b.created)), el('td', {}, T.reasons[b.reason] || b.reason), el('td', {}, bytes(b.bytes)),
      el('td', { class: 'actions' },
        el('button', { onclick: () => restoreBackup(b.name) }, T.restore),
        el('button', { class: 'danger', onclick: () => deleteBackup(b.name) }, T.delete)))));
  }
  async function busy(button, work) {
    const label = button.textContent;
    button.disabled = true; button.textContent = T.working;
    try { return await work(); } finally { button.disabled = false; button.textContent = label; }
  }
  $('#backupNow').addEventListener('click', e => busy(e.target, async () => { await api('POST', '/backups'); await loadBackups(); }).catch(fail));
  async function restoreBackup(name) {
    if (!confirm(T.confirmRestore(name))) return;
    try {
      const r = await api('POST', '/backups/restore?' + new URLSearchParams({ name }));
      alert(T.imported(r)); await loadBackups();
    } catch (e) { fail(e); }
  }
  async function deleteBackup(name) {
    if (!confirm(T.confirmDeleteBackup(name))) return;
    try { await api('DELETE', '/backups?' + new URLSearchParams({ name })); await loadBackups(); } catch (e) { fail(e); }
  }
  $('#exportBtn').addEventListener('click', e => busy(e.target, async () => {
    if (host && host.exportDb) { host.exportDb(); return; }
    const response = await api('GET', '/export');
    const blob = await response.blob();
    const name = /filename="([^"]+)"/.exec(response.headers.get('Content-Disposition') || '')?.[1] || 'cradle.ildb';
    const url = URL.createObjectURL(blob);
    el('a', { href: url, download: name }).click();
    setTimeout(() => URL.revokeObjectURL(url), 60000);
  }).catch(fail));
  $('#importBtn').addEventListener('click', () => {
    if (host && host.importDb) { host.importDb(); return; }
    $('#importFile').value = '';
    $('#importFile').click();
  });
  $('#importFile').addEventListener('change', async () => {
    const file = $('#importFile').files[0];
    if (!file || !confirm(T.confirmImport(file.name))) return;
    await busy($('#importBtn'), async () => {
      const r = await api('POST', '/import', file, true);
      alert(T.imported(r)); await loadBackups();
    }).catch(fail);
  });
  // The Android launcher reports the result of an import it streamed itself.
  window.cradleImported = json => { try { alert(T.imported(JSON.parse(json))); } catch (e) { /* ignore */ } loadBackups().catch(fail); };
  window.cradleFailed = message => alert(message);

  async function loadHistory() {
    const data = await api('GET', '/history');
    $('#history tbody').replaceChildren(...data.items.map(h => el('tr', {},
      el('td', {}, when(h.at)), el('td', {}, T.actions[h.action] || h.action), el('td', {}, `${h.collection} ${h.docId}`),
      el('td', { class: 'actions' }, h.undone || h.action === 'undo' ? el('span', { class: 'muted' }, h.undone ? T.undone : '')
        : el('button', { onclick: async () => { try { await api('POST', '/history/undo', { id: h.id }); await loadHistory(); } catch (e) { fail(e); } } }, T.undo)))));
  }

  async function start() {
    if (!token) { showLogin(); return; }
    try { await refreshStatus(); } catch (e) { if (e.code !== 'forbidden') { showLogin(); fail(e); } return; }
    $('#login').hidden = true; $('#tabs').hidden = false;
    showTab('players');
    if (!start.polling) start.polling = setInterval(() => refreshStatus().catch(() => {}), 10000);
  }
  start();
})();
