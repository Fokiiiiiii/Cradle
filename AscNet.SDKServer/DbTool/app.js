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
    findPlayer: 'UID・名前で絞り込み', filterOwned: '名前・ID で絞り込み', searchCatalog: '名前・ID で探す',
    back: '‹ 一覧', rawData: '生データ', sign: 'ひとこと', level: 'レベル', honorLevel: '栄誉レベル', currencies: '通貨',
    addItem: 'アイテムを追加', addCharacter: 'キャラを追加', addEquip: '装備を追加', equips: '装備', wearer: '装備中',
    quality: 'ランク', grade: '階級', breakthrough: '突破', set: '設定', add: '追加', remove: '外す', openPlayer: '開く',
    upTo: n => `最大 ${n}`, created: (a, b) => `作成 ${a}・最終ログイン ${b}`, count: n => `${n} 件`,
    more: n => `ほか ${n} 件（絞り込んでください）`, owned: '所持済み', noGameData: 'このプレイヤーはまだゲームに入っていないため、所持品とキャラはありません。',
    savedChange: '保存しました。「変更履歴」から元に戻せます。', confirmRemoveItem: n => `「${n}」を所持品から消しますか？「変更履歴」から元に戻せます。`,
    confirmRemoveEquip: n => `「${n}」を消しますか？「変更履歴」から元に戻せます。`, coating: '武器の塗装', unlock: '解放',
    unlocked: '解放済み', fashions: 'コーデ', addFashion: 'コーデを解放', max: '最大', itemsAll: '全アイテムを上限まで',
    charsAdd: '全キャラを追加', charsMax: '所持キャラを全員最大まで強化', equipsAdd: '全装備を追加', equipsMax: '所持装備を全部最大まで強化',
    confirmItemsAll: '全アイテムを上限まで増やしますか？上限を超えている数は減らしません。「変更履歴」から元に戻せます。',
    confirmCharsAdd: 'まだ持っていないキャラを全員追加しますか？「変更履歴」から元に戻せます。',
    confirmCharsMax: '所持キャラ全員のレベル・ランク・階級・スキル・解放を最大にしますか？装備は替えません。「変更履歴」から元に戻せます。',
    confirmEquipsAdd: 'まだ持っていない装備を 1 つずつ（レベル 1）追加しますか？「変更履歴」から元に戻せます。',
    confirmEquipsMax: '所持装備を全部、突破とレベルの最大まで強化しますか？「変更履歴」から元に戻せます。',
    confirmMaxChar: n => `「${n}」を最大まで強化しますか？「変更履歴」から元に戻せます。`,
    outcome: n => n ? `${n} 件を変更しました。「変更履歴」から元に戻せます。` : '変更はありませんでした（すでに最大です）。',
    errors: {
      'no-player': 'このプレイヤーは見つかりません。', 'no-game-data': 'このプレイヤーはまだゲームに入っていません。',
      'bad-item': 'そのアイテムはありません。', 'coating-item': '武器の塗装はバッグに入りません。「解放」で武器コーデを解放してください。',
      'bad-fashion': 'そのコーデはありません。', 'not-allowed': 'この操作はできません: ',
      'bad-count': '個数は 0 以上で入力してください。', 'bad-level': 'レベルが範囲外です。', 'bad-name': '名前は 1〜32 文字です。',
      'bad-sign': 'ひとことが長すぎます。', 'bad-honor-level': '栄誉レベルが範囲外です。', 'bad-character': 'そのキャラは追加できません。',
      'already-owned': 'すでに持っています。', 'not-owned': '持っていません（画面を開き直してください）。', 'bad-quality': 'そのランクは選べません。',
      'bad-grade': 'その階級は選べません。', 'bad-equip': 'その装備は追加できません。', 'bad-breakthrough': 'その突破段階は選べません。',
      equipped: 'キャラが装備中です。ゲーム内で外してから消してください。', 'bad-number': '数字で入力してください。', missing: '変更がありません。',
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
    findPlayer: 'Filter by UID or name', filterOwned: 'Filter by name or ID', searchCatalog: 'Search by name or ID',
    back: '‹ All players', rawData: 'Raw data', sign: 'Signature', level: 'Level', honorLevel: 'Honor level', currencies: 'Currencies',
    addItem: 'Add an item', addCharacter: 'Add a character', addEquip: 'Add equipment', equips: 'Equipment', wearer: 'Worn by',
    quality: 'Rank', grade: 'Grade', breakthrough: 'Breakthrough', set: 'Set', add: 'Add', remove: 'Remove', openPlayer: 'Open',
    upTo: n => `max ${n}`, created: (a, b) => `Created ${a} · last login ${b}`, count: n => `${n}`,
    more: n => `${n} more (filter to see them)`, owned: 'Owned', noGameData: 'This player has not entered the game yet, so there are no items or characters.',
    savedChange: 'Saved. You can undo it from History.', confirmRemoveItem: n => `Remove "${n}" from the bag? You can undo it from History.`,
    confirmRemoveEquip: n => `Remove "${n}"? You can undo it from History.`, coating: 'Weapon coating', unlock: 'Unlock',
    unlocked: 'Unlocked', fashions: 'Outfits', addFashion: 'Unlock an outfit', max: 'Max', itemsAll: 'Fill every item to its limit',
    charsAdd: 'Add every character', charsMax: 'Max every owned character', equipsAdd: 'Add every equipment', equipsMax: 'Max all owned equipment',
    confirmItemsAll: 'Raise every item to its limit? Counts already above it are left alone. You can undo it from History.',
    confirmCharsAdd: 'Add every character the player does not have yet? You can undo it from History.',
    confirmCharsMax: 'Raise level, rank, grade, skills and liberation of every owned character to the maximum? Gear is not changed. You can undo it from History.',
    confirmEquipsAdd: 'Add one level-1 copy of every equipment the player does not have yet? You can undo it from History.',
    confirmEquipsMax: 'Raise every owned equipment to its highest breakthrough and level? You can undo it from History.',
    confirmMaxChar: n => `Max "${n}"? You can undo it from History.`,
    outcome: n => n ? `Changed ${n}. You can undo it from History.` : 'Nothing changed (already at the maximum).',
    errors: {
      'no-player': 'This player was not found.', 'no-game-data': 'This player has not entered the game yet.',
      'bad-item': 'There is no such item.', 'coating-item': 'Weapon coatings are not kept in the bag. Use Unlock to unlock the weapon outfit.',
      'bad-fashion': 'There is no such outfit.', 'not-allowed': 'Not allowed: ',
      'bad-count': 'Enter a count of 0 or more.', 'bad-level': 'The level is out of range.', 'bad-name': 'Names are 1-32 characters.',
      'bad-sign': 'The signature is too long.', 'bad-honor-level': 'The honor level is out of range.', 'bad-character': 'That character cannot be added.',
      'already-owned': 'Already owned.', 'not-owned': 'Not owned (reopen the page).', 'bad-quality': 'That rank is not available.',
      'bad-grade': 'That grade is not available.', 'bad-equip': 'That equipment cannot be added.', 'bad-breakthrough': 'That breakthrough is not available.',
      equipped: 'A character is wearing it. Take it off in the game first.', 'bad-number': 'Enter a number.', missing: 'Nothing changed.',
      'game-online': 'The game is connected. Close it and try again.', 'restart-required': 'Restart the server first.',
      'bad-json': 'Not valid JSON: ', 'invalid-archive': 'This file cannot be loaded: ',
      'changed-since': 'It changed again afterwards; undo the newer change first.', 'id-changed': '_id cannot change.',
      forbidden: 'Open the page again (the server restarted).', network: 'Cannot reach the server. Is it running?',
    },
  };
  const T = (navigator.language || '').toLowerCase().startsWith('ja') ? ja : en;
  document.documentElement.lang = T === ja ? 'ja' : 'en';
  document.querySelectorAll('[data-t]').forEach(el => { if (typeof T[el.dataset.t] === 'string') el.textContent = T[el.dataset.t]; });
  document.querySelectorAll('[data-tp]').forEach(el => { if (typeof T[el.dataset.tp] === 'string') el.placeholder = T[el.dataset.tp]; });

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
      if (k.startsWith('on')) node.addEventListener(k.slice(2), v);
      else if (k === 'class') node.className = v;
      else if (k === 'value') node.value = v;
      else if (v === false || v == null) continue;
      else node.setAttribute(k, v === true ? '' : v);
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
    loaders[name]().catch(fail);
  }
  const loaders = { players: () => loadPlayers(), data: () => loadCollections(), backups: () => loadBackups(), history: () => loadHistory() };
  document.querySelectorAll('#tabs button').forEach(b => b.addEventListener('click', () => showTab(b.dataset.tab)));

  let players = [];
  async function loadPlayers() {
    if (viewing) { await openPlayer(viewing); return; }
    $('#playerList').hidden = false; $('#playerView').hidden = true;
    players = (await api('GET', '/players')).items;
    renderPlayers();
  }
  function renderPlayers() {
    const q = $('#playerFilter').value.trim().toLowerCase();
    const shown = players.filter(p => !q || String(p.uid).includes(q) || (p.name || '').toLowerCase().includes(q) || (p.username || '').toLowerCase().includes(q));
    $('#players tbody').replaceChildren(...shown.map(p => el('tr', { onclick: () => openPlayer(p.uid).catch(fail) },
      el('td', {}, p.uid), el('td', {}, p.username), el('td', {}, p.name || '—'), el('td', {}, p.level ?? '—'),
      el('td', { class: 'actions' }, el('button', { onclick: e => { e.stopPropagation(); openPlayer(p.uid).catch(fail); } }, T.openPlayer)))));
  }
  $('#playerFilter').addEventListener('input', renderPlayers);

  // ---- one player ----
  let viewing = null;
  let player = null;
  const catalogs = {};
  async function catalog(kind) {
    if (!catalogs[kind]) {
      catalogs[kind] = api('GET', '/catalog?' + new URLSearchParams({ kind })).then(r => r.items).catch(e => { delete catalogs[kind]; throw e; });
    }
    return catalogs[kind];
  }
  const fullName = x => x.detail ? `${x.name} · ${x.detail}` : x.name;
  const matches = (q, x) => !q || String(x.id) === q || fullName(x).toLowerCase().includes(q);
  const stamp = unix => unix ? new Date(unix * 1000).toLocaleString() : '—';

  function notice(text, isError) {
    const n = $('#playerNotice');
    n.hidden = !text; n.textContent = text || ''; n.classList.toggle('error', !!isError);
    if (text && !isError) setTimeout(() => { if (n.textContent === text) n.hidden = true; }, 4000);
  }
  async function change(path, body, button, message) {
    notice('');
    const run = async () => {
      try {
        const data = await api('POST', '/player' + path, Object.assign({ uid: viewing }, body));
        await openPlayer(viewing, true);
        notice(message ? message(data.result) : T.savedChange);
      } catch (e) { notice(e.message, true); }
    };
    return button ? busy(button, run) : run();
  }

  $('#playerBack').addEventListener('click', () => { viewing = null; loadPlayers().catch(fail); });
  $('#playerRaw').addEventListener('click', () => openData('players', { 'player_data.Id': viewing }));

  // Build-up steps: the same steps as the in-game /item, /character and /equip commands.
  const outcome = r => T.outcome(r ? r.documents && r.changed : 0);
  [['#itemsAll', '/item/all', T.confirmItemsAll], ['#charsAdd', '/character/all', T.confirmCharsAdd],
    ['#charsMax', '/character/max', T.confirmCharsMax], ['#equipsAdd', '/equip/all', T.confirmEquipsAdd],
    ['#equipsMax', '/equip/max', T.confirmEquipsMax]].forEach(([id, path, question]) => {
    $(id).addEventListener('click', e => { if (confirm(question)) change(path, {}, e.target, outcome); });
  });

  async function openPlayer(uid, keep) {
    const data = await api('GET', '/player?' + new URLSearchParams({ uid }));
    const fresh = viewing !== uid;
    viewing = uid; player = data.player;
    $('#playerList').hidden = true; $('#playerView').hidden = false;
    if (!keep) notice('');
    const p = player.profile;
    $('#playerTitle').textContent = `${p.name || '—'}  (UID ${p.uid})`;
    if (fresh || !keep) {
      $('#pfName').value = p.name || ''; $('#pfSign').value = p.sign || '';
    }
    $('#pfLevel').value = p.level; $('#pfLevel').max = p.maxLevel; $('#pfLevelMax').textContent = T.upTo(p.maxLevel);
    $('#pfHonor').value = p.honorLevel; $('#pfHonor').max = p.maxHonorLevel; $('#pfHonorMax').textContent = T.upTo(p.maxHonorLevel);
    $('#pfDates').textContent = T.created(stamp(p.createTime), stamp(p.lastLoginTime));
    if (!player.hasInventory || !player.hasCharacters) notice(T.noGameData);
    renderCurrencies(); renderItems(); renderCharacters(); renderEquips();
    $('#fashionCount').textContent = T.count(player.fashions.length);
    const noGame = !player.hasInventory || !player.hasCharacters;
    ['#itemsAll', '#charsAdd', '#charsMax', '#equipsAdd', '#equipsMax'].forEach(id => { $(id).disabled = noGame; });
    document.dispatchEvent(new CustomEvent('dbtool:player', { detail: { uid, keep: !!keep, fresh } }));
    if (fresh) document.querySelectorAll('.picker').forEach(pk => { pk.querySelector('input').value = ''; pk.querySelector('.results').replaceChildren(); });
    else document.querySelectorAll('.picker').forEach(pk => pk.querySelector('input').dispatchEvent(new Event('input')));
  }

  $('#profileForm').addEventListener('submit', e => {
    e.preventDefault();
    const p = player.profile; const body = {};
    if ($('#pfName').value.trim() !== (p.name || '')) body.name = $('#pfName').value;
    if ($('#pfSign').value !== (p.sign || '')) body.sign = $('#pfSign').value;
    if (Number($('#pfLevel').value) !== p.level) body.level = Number($('#pfLevel').value);
    if (Number($('#pfHonor').value) !== p.honorLevel) body.honorLevel = Number($('#pfHonor').value);
    if (!Object.keys(body).length) { notice(T.errors.missing); return; }
    change('/profile', body, e.submitter || $('#profileForm button'));
  });

  function countForm(item, compact) {
    const input = el('input', { class: 'num', type: 'number', inputmode: 'numeric', min: 0, max: item.max, value: item.count, 'aria-label': item.name });
    return el('form', { onsubmit: e => { e.preventDefault(); change('/item', { id: item.id, count: Number(input.value) }, e.submitter); } },
      input, el('button', {}, T.set), compact ? '' : el('small', { class: 'muted' }, T.upTo(item.max)));
  }
  function renderCurrencies() {
    $('#currencyList').replaceChildren(...player.currencies.map(c => el('form', {
      onsubmit: e => { e.preventDefault(); change('/item', { id: c.id, count: Number(e.target.elements.n.value) }, e.submitter); },
    }, el('label', { for: 'cur' + c.id }, c.name, el('small', { class: 'muted' }, ' ' + T.upTo(c.max))),
      el('input', { id: 'cur' + c.id, name: 'n', class: 'num', type: 'number', inputmode: 'numeric', min: 0, max: c.max, value: c.count }),
      el('button', {}, T.set))));
  }

  const LIMIT = 200;
  function renderItems() {
    const q = $('#itemFilter').value.trim().toLowerCase();
    const shown = player.items.filter(x => matches(q, x));
    $('#itemCount').textContent = T.count(player.items.length);
    $('#itemList').replaceChildren(...shown.slice(0, LIMIT).map(item => el('tr', {},
      el('td', { class: 'name' }, item.name, el('small', {}, `ID ${item.id}`)),
      el('td', {}, countForm(item, true)),
      el('td', { class: 'actions' }, el('button', { class: 'danger', onclick: e => {
        if (confirm(T.confirmRemoveItem(item.name))) change('/item/remove', { id: item.id }, e.target);
      } }, T.remove)))));
    $('#itemMore').textContent = shown.length > LIMIT ? T.more(shown.length - LIMIT) : '';
  }
  $('#itemFilter').addEventListener('input', renderItems);

  function options(values, current) {
    return values.map(v => el('option', { value: v, selected: v === current }, v));
  }
  function renderCharacters() {
    $('#charCount').textContent = T.count(player.characters.length);
    $('#charList').replaceChildren(...player.characters.map(c => {
      const level = el('input', { class: 'num', type: 'number', inputmode: 'numeric', min: 1, max: c.maxLevel, value: c.level, 'aria-label': T.level });
      const quality = el('select', { 'aria-label': T.quality }, ...options(c.qualities, c.quality));
      const grade = el('select', { 'aria-label': T.grade }, ...options(c.grades, c.grade));
      const save = el('button', { onclick: e => {
        const body = { id: c.id };
        if (Number(level.value) !== c.level) body.level = Number(level.value);
        if (Number(quality.value) !== c.quality) body.quality = Number(quality.value);
        if (Number(grade.value) !== c.grade) body.grade = Number(grade.value);
        if (Object.keys(body).length === 1) { notice(T.errors.missing); return; }
        change('/character/set', body, e.target);
      } }, T.save);
      return el('tr', {},
        el('td', { class: 'name' }, c.name, el('small', {}, `${c.detail || ''}  ID ${c.id}`)),
        el('td', {}, level, el('small', { class: 'muted' }, ' / ' + c.maxLevel)),
        el('td', {}, quality), el('td', {}, grade), el('td', { class: 'actions' }, save,
          el('button', { onclick: e => { if (confirm(T.confirmMaxChar(c.name))) change('/character/max', { id: c.id }, e.target, outcome); } }, T.max)));
    }));
  }

  function renderEquips() {
    const q = $('#equipFilter').value.trim().toLowerCase();
    const shown = player.equips.filter(x => !q || String(x.id) === q || String(x.templateId) === q || x.name.toLowerCase().includes(q)
      || (x.wearer || '').toLowerCase().includes(q));
    $('#equipCount').textContent = T.count(player.equips.length);
    $('#equipList').replaceChildren(...shown.slice(0, LIMIT).map(x => {
      const level = el('input', { class: 'num', type: 'number', inputmode: 'numeric', min: 1, max: x.maxLevel, value: x.level, 'aria-label': T.level });
      const breakthrough = el('select', { 'aria-label': T.breakthrough }, ...options(x.breakthroughs.length ? x.breakthroughs : [x.breakthrough], x.breakthrough));
      return el('tr', {},
        el('td', { class: 'name' }, x.name, el('small', {}, `ID ${x.templateId} · #${x.id}`)),
        el('td', {}, x.wearer || '—'),
        el('td', {}, level, el('small', { class: 'muted' }, ' / ' + x.maxLevel)),
        el('td', {}, breakthrough),
        el('td', { class: 'actions' },
          el('button', { onclick: e => {
            const body = { equipId: x.id };
            if (Number(level.value) !== x.level) body.level = Number(level.value);
            if (Number(breakthrough.value) !== x.breakthrough) body.breakthrough = Number(breakthrough.value);
            if (Object.keys(body).length === 1) { notice(T.errors.missing); return; }
            change('/equip/set', body, e.target);
          } }, T.save),
          el('button', { onclick: e => change('/equip/max', { equipId: x.id }, e.target, outcome) }, T.max),
          el('button', { class: 'danger', disabled: x.characterId !== 0, onclick: e => {
            if (confirm(T.confirmRemoveEquip(x.name))) change('/equip/remove', { equipId: x.id }, e.target);
          } }, T.remove)));
    }));
    $('#equipMore').textContent = shown.length > LIMIT ? T.more(shown.length - LIMIT) : '';
  }
  $('#equipFilter').addEventListener('input', renderEquips);

  // Search the game's tables and add from the results.
  document.querySelectorAll('.picker').forEach(picker => {
    const kind = picker.dataset.kind;
    const input = picker.querySelector('input');
    const results = picker.querySelector('.results');
    let seq = 0;
    input.addEventListener('input', async () => {
      const q = input.value.trim().toLowerCase();
      const mine = ++seq;
      if (!q) { results.replaceChildren(); return; }
      let list;
      try { list = await catalog(kind); } catch (e) { notice(e.message, true); return; }
      if (mine !== seq || !player) return;
      const owned = kind === 'character' ? new Set(player.characters.map(c => c.id))
        : kind === 'item' ? new Map(player.items.map(i => [i.id, i])) : null;
      results.replaceChildren(...list.filter(x => matches(q, x)).slice(0, 30).map(x => {
        const label = el('span', {}, el('span', { class: 'q' }, x.quality ? '★' + x.quality : ''), fullName(x), el('small', {}, `ID ${x.id}`));
        if (kind === 'item') {
          if (x.coating) return el('div', { class: 'hit' }, label, el('small', { class: 'muted' }, T.coating + ' '),
            el('button', { onclick: e => change('/item', { id: x.id, count: 1 }, e.target) }, T.unlock));
          const have = owned.get(x.id);
          return el('div', { class: 'hit' }, label, countForm({ id: x.id, name: x.name, max: x.max, count: have ? have.count : 1 }, true));
        }
        if (kind === 'character' && owned.has(x.id)) return el('div', { class: 'hit' }, label, el('small', { class: 'muted' }, T.owned));
        if (kind === 'fashion') {
          if (player.fashions.includes(x.id)) return el('div', { class: 'hit' }, label, el('small', { class: 'muted' }, T.unlocked));
          return el('div', { class: 'hit' }, label, el('button', { onclick: e => change('/fashion', { id: x.id }, e.target, outcome) }, T.unlock));
        }
        return el('div', { class: 'hit' }, label, el('button', { onclick: e => change(kind === 'character' ? '/character' : '/equip', { id: x.id }, e.target) }, T.add));
      }));
    });
  });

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
      el('td', {}, when(h.at)), el('td', {}, T.actions[h.action] || h.action), el('td', {}, h.note || `${h.collection} ${h.docId}`),
      el('td', { class: 'actions' }, h.undone || h.action === 'undo' || (T.noUndo && T.noUndo[h.action]) ? el('span', { class: 'muted' }, h.undone ? T.undone : (T.noUndo && T.noUndo[h.action]) || '')
        : el('button', { onclick: async () => { try { await api('POST', '/history/undo', { id: h.id }); await loadHistory(); } catch (e) { fail(e); } } }, T.undo)))));
  }

  // Pages added by admin.js (stages, account deletion, server settings) build on these.
  window.DbTool = { T, api, el, busy, fail, notice, loaders, showTab, openPlayer: (uid, keep) => openPlayer(uid, keep), viewing: () => viewing };

  async function start() {
    if (!token) { showLogin(); return; }
    try { await refreshStatus(); } catch (e) { if (e.code !== 'forbidden') { showLogin(); fail(e); } return; }
    $('#login').hidden = true; $('#tabs').hidden = false;
    showTab('players');
    if (!start.polling) start.polling = setInterval(() => refreshStatus().catch(() => {}), 10000);
  }
  start();
})();
