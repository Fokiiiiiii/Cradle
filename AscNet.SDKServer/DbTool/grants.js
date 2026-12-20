'use strict';
// Items added one by one, mail with attachments, and cosmetics on the player page. Builds on window.DbTool (app.js).
(() => {
  const D = window.DbTool;
  if (!D) return;
  const { T, api, el, busy, notice } = D;
  const ja = document.documentElement.lang === 'ja';
  const G = ja ? {
    addTitle: 'アイテムを入れる', addHelp: '名前か ID で探して選び、個数を決めて「入れる」を押します。持っていないアイテムも入れられます。いくつか選んでまとめて入れることもできます。',
    search: '名前・ID で探す', pick: '選ぶ', picked: '選択中', give: '入れる', clearQueue: '選び直す', toMax: '上限まで',
    held: n => `所持 ${n}`, limit: n => `上限 ${n}`, nothingPicked: '入れるアイテムを選んでください。',
    giveConfirm: n => `${n} 種類のアイテムを入れますか？「変更履歴」から元に戻せます。`,
    added: n => `${n} 種類を入れました。「変更履歴」から元に戻せます。`,
    clampedLine: (name, got, want, max) => `「${name}」は上限 ${max} で止まりました（${want} 個のうち ${got} 個）。`,
    becameLine: (name, list) => `「${name}」は ${list} になりました。`,
    typeNames: { Item: 'アイテム', Character: 'キャラ', Equip: '装備', Fashion: 'コーデ', WeaponFashion: '武器コーデ', HeadPortrait: 'アイコン',
      ChatEmoji: 'スタンプ', Nameplate: 'ネームプレート', Furniture: '家具', MainUiSkin: 'メイン画面の背景', Partner: '補助機' },
    itemTypes: { 1: '資産', 3: '通貨', 4: '素材', 8: '欠片', 16: 'ギフト', 32: '武器コーデ', 128: '消耗品', 2052: 'キャラ経験値', 4100: '装備経験値',
      4104: '装備経験値', 8196: '共鳴素材', 16388: '家具素材', 65540: '交換用通貨', 131076: '特別な交換通貨', 262148: '非表示', 524292: '好感度ギフト',
      1048580: 'イベント通貨', 2097156: 'イベント通貨', 4194308: 'イベントアイテム', 8388612: 'TRPG アイテム', 33554436: '補助機経験値' },
    mailTitle: 'メールを送る', mailHelp: '次にゲームに入ったとき、メールボックスに届きます。添付はメールボックスで受け取ります（そのとき所持数の上限を超える分は受け取れません）。',
    sender: '差出人', subject: '件名', body: '本文', days: '保存日数（0 は無期限）', attach: '添付するものを探す', send: '送る',
    attachKinds: { item: 'アイテム', character: 'キャラ', equip: '装備', fashion: 'コーデ' }, attachments: '添付',
    sent: 'メールを送りました。次のログインで届きます。', mails: n => `届いているメール（${n} 通）`, noMails: 'メールはありません。',
    status: { 0: '未読', 1: '既読', 3: '受け取り済み' }, never: '無期限', until: t => `${t} まで`, protectedMail: 'お知らせ（消せません）',
    confirmMailDelete: t => `メール「${t}」を消しますか？「変更履歴」から元に戻せます。`, mailNeedsTitle: '件名を入れてください。',
    cosTitle: '見た目・コレクション', cosHelp: 'ゲーム内の /unlock と同じ決まりで解放します。使用中のものは外せません。',
    kinds: { medal: 'メダル', nameplate: 'ネームプレート', emoji: 'スタンプ', title: '称号', chatboard: 'チャット枠', portrait: 'アイコン・フレーム',
      furniture: '家具', fashion: 'コーデ' },
    owned: n => `所持 ${n}`, unlockAll: 'すべて解放', unlock: '解放', remove: '外す', inUse: '使用中', count: '個数', placed: n => `配置中 ${n}`,
    confirmAll: k => `${k}をすべて解放しますか？「変更履歴」から元に戻せます。`,
    confirmRemove: n => `「${n}」を外しますか？「変更履歴」から元に戻せます。`,
    unlocked: r => r.granted ? `${r.granted} 件を解放しました（すでに所持 ${r.already} 件${r.skipped ? `、解放できないもの ${r.skipped} 件` : ''}）。` : `新しく解放したものはありません（すでに所持 ${r.already} 件）。`,
    portraitKinds: { 1: 'アイコン', 2: 'フレーム' }, expires: t => `期限 ${t}`, score: (s, q) => `スコア ${s}・品質 ${q}`,
    errors: {
      'too-many': '一度に入れられる数を超えています。', 'bad-sender': '差出人が長すぎます。', 'bad-title': '件名は 1〜64 文字です。',
      'bad-content': '本文が長すぎます。', 'bad-days': '保存日数は 0〜365 です。', 'over-limit': '添付がそのアイテムの上限を超えています: ',
      'bad-attachment': 'これはメールで送れません: ', 'mail-protected': 'このお知らせはログインのたびに戻るため、消せません。',
      'in-use': '使用中です。ゲーム内で別のものに替えてから外してください。', 'default-outfit': 'キャラの初期コーデは外せません。',
      'bad-kind': '種類が正しくありません。', 'not-allowed': 'この操作はできません: ',
    },
  } : {
    addTitle: 'Add items', addHelp: 'Search by name or ID, pick, set a count and press Add. Items the player does not own yet work too, and you can pick several and add them together.',
    search: 'Search by name or ID', pick: 'Pick', picked: 'Picked', give: 'Add', clearQueue: 'Clear', toMax: 'Up to the limit',
    held: n => `Owned ${n}`, limit: n => `Limit ${n}`, nothingPicked: 'Pick an item to add.',
    giveConfirm: n => `Add ${n} item kind(s)? You can undo it from History.`,
    added: n => `Added ${n} item kind(s). You can undo it from History.`,
    clampedLine: (name, got, want, max) => `"${name}" stopped at its limit of ${max} (${got} of ${want} added).`,
    becameLine: (name, list) => `"${name}" became ${list}.`,
    typeNames: { Item: 'item', Character: 'character', Equip: 'equipment', Fashion: 'outfit', WeaponFashion: 'weapon outfit', HeadPortrait: 'portrait',
      ChatEmoji: 'emoji', Nameplate: 'nameplate', Furniture: 'furniture', MainUiSkin: 'main screen skin', Partner: 'partner' },
    itemTypes: { 1: 'Asset', 3: 'Currency', 4: 'Material', 8: 'Fragment', 16: 'Gift', 32: 'Weapon outfit', 128: 'Consumable', 2052: 'Character EXP',
      4100: 'Equipment EXP', 4104: 'Equipment EXP', 8196: 'Resonance material', 16388: 'Furniture material', 65540: 'Exchange currency',
      131076: 'Special exchange currency', 262148: 'Hidden', 524292: 'Affection gift', 1048580: 'Event currency', 2097156: 'Event currency',
      4194308: 'Event item', 8388612: 'TRPG item', 33554436: 'Partner EXP' },
    mailTitle: 'Send a mail', mailHelp: 'It arrives in the mailbox at the next login. Attachments are collected in the mailbox (an item that would exceed its limit cannot be collected then).',
    sender: 'Sender', subject: 'Title', body: 'Text', days: 'Keep for days (0 = no limit)', attach: 'Search something to attach', send: 'Send',
    attachKinds: { item: 'Items', character: 'Characters', equip: 'Equipment', fashion: 'Outfits' }, attachments: 'Attachments',
    sent: 'Mail sent. It arrives at the next login.', mails: n => `Mailbox (${n})`, noMails: 'No mail.',
    status: { 0: 'Unread', 1: 'Read', 3: 'Collected' }, never: 'No limit', until: t => `until ${t}`, protectedMail: 'Notice (cannot be deleted)',
    confirmMailDelete: t => `Delete the mail "${t}"? You can undo it from History.`, mailNeedsTitle: 'Enter a title.',
    cosTitle: 'Cosmetics and collections', cosHelp: 'Unlocks follow the same rules as the in-game /unlock. Entries in use cannot be removed.',
    kinds: { medal: 'Medals', nameplate: 'Nameplates', emoji: 'Emojis', title: 'Titles', chatboard: 'Chat boards', portrait: 'Portraits and frames',
      furniture: 'Furniture', fashion: 'Outfits' },
    owned: n => `Owned ${n}`, unlockAll: 'Unlock all', unlock: 'Unlock', remove: 'Remove', inUse: 'In use', count: 'Count', placed: n => `${n} placed`,
    confirmAll: k => `Unlock all ${k}? You can undo it from History.`,
    confirmRemove: n => `Remove "${n}"? You can undo it from History.`,
    unlocked: r => r.granted ? `Unlocked ${r.granted} (${r.already} already owned${r.skipped ? `, ${r.skipped} cannot be unlocked` : ''}).` : `Nothing new to unlock (${r.already} already owned).`,
    portraitKinds: { 1: 'Portrait', 2: 'Frame' }, expires: t => `Expires ${t}`, score: (s, q) => `Score ${s} · quality ${q}`,
    errors: {
      'too-many': 'Too many at once.', 'bad-sender': 'The sender is too long.', 'bad-title': 'Titles are 1-64 characters.',
      'bad-content': 'The text is too long.', 'bad-days': 'Days are 0 to 365.', 'over-limit': 'An attachment exceeds the item\'s limit: ',
      'bad-attachment': 'This cannot be sent by mail: ', 'mail-protected': 'This notice comes back at every login and cannot be deleted.',
      'in-use': 'The player is using it. Change it in the game first.', 'default-outfit': 'A character\'s default outfit cannot be removed.',
      'bad-kind': 'Unknown kind.', 'not-allowed': 'Not allowed: ',
    },
  };
  Object.assign(T.errors, G.errors);

  const $ = s => document.querySelector(s);
  const view = $('#playerView');
  const stamp = unix => unix ? new Date(unix * 1000).toLocaleString() : '—';
  const LIMIT = 30;

  // ---- catalogs (names for ids) ----
  const catalogs = {};
  function catalog(kind) {
    if (!catalogs[kind]) {
      const path = ['item', 'character', 'equip', 'fashion'].includes(kind) ? '/catalog?' : '/cosmetics/catalog?';
      catalogs[kind] = api('GET', path + new URLSearchParams({ kind })).then(r => {
        r.byId = new Map(r.items.map(x => [x.id, x]));
        return r;
      }).catch(e => { delete catalogs[kind]; throw e; });
    }
    return catalogs[kind];
  }
  const label = x => x.detail ? `${x.name} · ${x.detail}` : x.name;
  const found = (q, x) => String(x.id) === q || label(x).toLowerCase().includes(q);
  // Reward types the mail box uses for attachments: 1 item, 2 character, 3 equipment, 4 outfit.
  const kindOfReward = { 1: 'item', 2: 'character', 3: 'equip', 4: 'fashion' };

  // A search box over a catalog; `render(entry)` returns the result row's controls.
  function searchBox(kindOf, render, placeholder) {
    const input = el('input', { type: 'search', placeholder: placeholder || G.search, autocomplete: 'off' });
    const results = el('div', { class: 'results' });
    let seq = 0;
    const run = async () => {
      const q = input.value.trim().toLowerCase(); const mine = ++seq;
      if (!q) { results.replaceChildren(); return; }
      let list;
      try { list = (await catalog(kindOf())).items; } catch (e) { results.replaceChildren(el('div', { class: 'error' }, e.message)); return; }
      if (mine !== seq) return;
      results.replaceChildren(...list.filter(x => found(q, x)).slice(0, LIMIT).map(x => el('div', { class: 'hit' },
        el('span', {}, el('span', { class: 'q' }, x.quality ? '★' + x.quality : ''), label(x), el('small', {}, `ID ${x.id}`)), ...render(x))));
    };
    input.addEventListener('input', run);
    return { input, results, refresh: run, clear: () => { input.value = ''; results.replaceChildren(); } };
  }

  async function post(path, body, button) {
    notice('');
    const work = async () => {
      const data = await api('POST', path, Object.assign({ uid: D.viewing() }, body));
      await D.openPlayer(D.viewing(), true);
      return data.result;
    };
    return button ? busy(button, work) : work();
  }

  // ---- items, one by one ----
  const itemsCard = $('#itemList').closest('.card');
  const queue = new Map(); // id -> { entry, count }
  const queueBody = el('tbody');
  const giveButton = el('button', { class: 'primary', type: 'button' }, G.give);
  const clearButton = el('button', { type: 'button' }, G.clearQueue);
  const ownedCount = id => (D.player().items.find(x => x.id === id) || {}).count || 0;
  const itemSearch = searchBox(() => 'item', x => [
    el('small', { class: 'muted' }, [G.itemTypes[x.type] || '', x.coating ? '' : G.limit(x.max), G.held(ownedCount(x.id))].filter(Boolean).join(' · ')),
    el('button', { type: 'button', onclick: () => { if (!queue.has(x.id)) queue.set(x.id, { entry: x, count: 1 }); renderQueue(); } },
      queue.has(x.id) ? G.picked : G.pick),
  ]);
  function renderQueue() {
    queueBody.replaceChildren(...[...queue.values()].map(q => {
      const room = Math.max(1, q.entry.max - ownedCount(q.entry.id));
      const input = el('input', { class: 'num', type: 'number', inputmode: 'numeric', min: 1, max: 999999999, value: q.count, 'aria-label': G.count });
      input.addEventListener('input', () => { q.count = Math.max(1, Math.floor(Number(input.value) || 1)); });
      return el('tr', {},
        el('td', { class: 'name' }, label(q.entry), el('small', {}, `ID ${q.entry.id} · ${G.itemTypes[q.entry.type] || ''} · ${G.limit(q.entry.max)} · ${G.held(ownedCount(q.entry.id))}`)),
        el('td', {}, q.entry.coating ? el('span', { class: 'muted' }, G.typeNames.WeaponFashion) : input),
        el('td', { class: 'actions' },
          q.entry.coating ? '' : el('button', { type: 'button', onclick: () => { q.count = room; input.value = room; } }, G.toMax),
          el('button', { type: 'button', class: 'danger', onclick: () => { queue.delete(q.entry.id); renderQueue(); } }, '×')));
    }));
    giveButton.disabled = queue.size === 0;
    clearButton.hidden = queue.size === 0;
    itemSearch.refresh();
  }
  clearButton.addEventListener('click', () => { queue.clear(); renderQueue(); });
  giveButton.addEventListener('click', async () => {
    if (!queue.size) { notice(G.nothingPicked, true); return; }
    if (queue.size > 1 && !confirm(G.giveConfirm(queue.size))) return;
    const items = [...queue.values()].map(q => ({ id: q.entry.id, count: q.entry.coating ? 1 : q.count }));
    const names = new Map([...queue.values()].map(q => [q.entry.id, q.entry.name]));
    try {
      const r = await post('/player/items/add', { items }, giveButton);
      queue.clear(); renderQueue(); itemSearch.clear();
      notice([G.added(r.lines.length), ...await describeLines(r.lines, names)].join('\n'));
    } catch (e) { notice(e.message, true); }
  });
  async function describeLines(lines, names) {
    const out = [];
    for (const line of lines) {
      const name = names.get(line.id) || `#${line.id}`;
      if (line.clamped) out.push(G.clampedLine(name, line.after - line.before, line.requested, line.max));
      if (line.became.length) {
        const parts = [];
        for (const b of line.became) {
          let what = `#${b.id}`;
          const kind = b.type === 'Item' ? 'item' : b.type === 'Character' ? 'character' : b.type === 'Equip' ? 'equip'
            : b.type === 'Fashion' ? 'fashion' : null;
          if (kind) { try { const c = await catalog(kind); what = (c.byId.get(b.id) || {}).name || what; } catch (e) { /* keep the id */ } }
          parts.push(`${G.typeNames[b.type] || b.type} ${what}${b.count > 1 ? ' ×' + b.count : ''}`);
        }
        out.push(G.becameLine(name, parts.join('、')));
      }
    }
    return out;
  }
  const addSection = el('div', { class: 'grant' },
    el('h3', {}, G.addTitle), el('p', { class: 'muted small' }, G.addHelp), itemSearch.input, itemSearch.results,
    el('table', { class: 'list queue' }, queueBody), el('div', { class: 'row' }, giveButton, clearButton));
  itemsCard.insertBefore(addSection, itemsCard.querySelector('.bulk'));
  renderQueue();

  // ---- mail ----
  const mailCard = el('div', { class: 'card', id: 'mailCard' });
  const cosCard = el('div', { class: 'card', id: 'cosmeticCard' });
  const anchor = $('#stageCard');
  if (anchor) view.insertBefore(mailCard, anchor); else view.append(mailCard);
  view.insertBefore(cosCard, mailCard.nextSibling);

  const mailSender = el('input', { maxlength: 32, autocomplete: 'off', placeholder: 'Cradle' });
  const mailSubject = el('input', { maxlength: 64, autocomplete: 'off' });
  const mailBody = el('textarea', { maxlength: 2000, rows: 4 });
  const mailDays = el('input', { class: 'num', type: 'number', inputmode: 'numeric', min: 0, max: 365, value: 0 });
  const attachKind = el('select', { 'aria-label': G.attachments }, ...Object.entries(G.attachKinds).map(([k, v]) => el('option', { value: k }, v)));
  const attached = new Map();
  const attachBody = el('tbody');
  const attachSearch = searchBox(() => attachKind.value, x => [
    el('button', { type: 'button', onclick: () => { attached.set(x.id, { entry: x, count: 1, kind: attachKind.value }); renderAttached(); } }, T.add),
  ], G.attach);
  attachKind.addEventListener('change', attachSearch.refresh);
  function renderAttached() {
    attachBody.replaceChildren(...[...attached.values()].map(a => {
      const single = a.kind !== 'item' || a.entry.coating;
      const input = el('input', { class: 'num', type: 'number', inputmode: 'numeric', min: 1, max: a.entry.max || 1, value: a.count, 'aria-label': G.count });
      input.addEventListener('input', () => { a.count = Math.max(1, Math.floor(Number(input.value) || 1)); });
      return el('tr', {}, el('td', { class: 'name' }, label(a.entry), el('small', {}, `ID ${a.entry.id}`)),
        el('td', {}, single ? '×1' : input),
        el('td', { class: 'actions' }, el('button', { type: 'button', class: 'danger', onclick: () => { attached.delete(a.entry.id); renderAttached(); } }, '×')));
    }));
  }
  const sendButton = el('button', { class: 'primary', type: 'button' }, G.send);
  sendButton.addEventListener('click', async () => {
    if (!mailSubject.value.trim()) { notice(G.mailNeedsTitle, true); return; }
    const goods = [...attached.values()].map(a => ({ id: a.entry.id, count: a.kind === 'item' && !a.entry.coating ? a.count : 1 }));
    try {
      await post('/player/mail', { sender: mailSender.value, title: mailSubject.value, content: mailBody.value, days: Number(mailDays.value) || 0, goods }, sendButton);
      mailSubject.value = ''; mailBody.value = ''; attached.clear(); renderAttached(); attachSearch.clear();
      notice(G.sent);
    } catch (e) { notice(e.message, true); }
  });
  const mailList = el('div');
  mailCard.append(el('h2', {}, G.mailTitle), el('p', { class: 'muted small' }, G.mailHelp),
    el('div', { class: 'fields' },
      el('label', {}, el('span', {}, G.sender), mailSender),
      el('label', {}, el('span', {}, G.subject), mailSubject),
      el('label', {}, el('span', {}, G.days), mailDays)),
    el('label', { class: 'stack wide' }, el('span', { class: 'muted' }, G.body), mailBody),
    el('h3', {}, G.attachments), el('div', { class: 'row' }, attachKind, attachSearch.input), attachSearch.results,
    el('table', { class: 'list queue' }, attachBody), el('div', { class: 'row' }, sendButton), mailList);

  async function goodsText(g) {
    const kind = kindOfReward[g.type];
    let name = `#${g.templateId}`;
    if (kind) { try { name = ((await catalog(kind)).byId.get(g.templateId) || {}).name || name; } catch (e) { /* keep the id */ } }
    return g.count > 1 ? `${name} ×${g.count}` : name;
  }
  async function renderMails(uid) {
    const mails = (await api('GET', '/player/mails?' + new URLSearchParams({ uid }))).mails;
    if (D.viewing() !== uid) return;
    const rows = [];
    for (const m of mails) {
      const goods = (await Promise.all(m.goods.map(goodsText))).join('、');
      rows.push(el('tr', {},
        el('td', { class: 'name' }, m.title, el('small', {}, `${m.sender} · ${stamp(m.sendTime)} · ${m.expireTime ? G.until(stamp(m.expireTime)) : G.never}`),
          goods ? el('small', {}, goods) : ''),
        el('td', {}, m.protected ? el('span', { class: 'muted' }, G.protectedMail) : (G.status[m.status] || m.status)),
        el('td', { class: 'actions' }, el('button', { class: 'danger', disabled: m.protected, onclick: e => {
          if (confirm(G.confirmMailDelete(m.title))) post('/player/mail/delete', { id: m.id }, e.target).then(() => notice(T.savedChange)).catch(err => notice(err.message, true));
        } }, T.delete))));
    }
    mailList.replaceChildren(el('h3', {}, G.mails(mails.length)),
      mails.length ? el('table', { class: 'list' }, el('tbody', {}, ...rows)) : el('p', { class: 'muted' }, G.noMails));
  }

  // ---- cosmetics ----
  let cosKind = 'medal';
  let owned = null;
  const kindTabs = el('div', { class: 'row chips' }, ...Object.entries(G.kinds).map(([k, v]) => el('button', { type: 'button', 'data-kind': k,
    onclick: () => { cosKind = k; cosSearch.clear(); renderCosmetics(); } }, v)));
  const ownedBody = el('tbody');
  const ownedHead = el('h3');
  const allButton = el('button', { type: 'button' }, G.unlockAll);
  allButton.addEventListener('click', () => {
    if (!confirm(G.confirmAll(G.kinds[cosKind]))) return;
    post('/player/cosmetic', { kind: cosKind, all: true }, allButton).then(r => notice(G.unlocked(r))).catch(e => notice(e.message, true));
  });
  const cosSearch = searchBox(() => cosKind, x => {
    const have = owned && (owned[cosKind] || []).find(o => o.id === x.id);
    const extra = cosKind === 'portrait' ? el('small', { class: 'muted' }, G.portraitKinds[x.type] || '') : '';
    if (cosKind === 'furniture') {
      const n = el('input', { class: 'num', type: 'number', inputmode: 'numeric', min: 1, value: 1, 'aria-label': G.count });
      return [have ? el('small', { class: 'muted' }, G.owned(have.count)) : '', n,
        el('button', { type: 'button', onclick: e => post('/player/cosmetic', { kind: 'furniture', id: x.id, count: Number(n.value) || 1 }, e.target)
          .then(r => notice(G.unlocked(r))).catch(err => notice(err.message, true)) }, T.add)];
    }
    if (have) return [extra, el('small', { class: 'muted' }, G.owned(1))];
    return [extra, el('button', { type: 'button', onclick: e => post('/player/cosmetic', { kind: cosKind, id: x.id }, e.target)
      .then(r => notice(G.unlocked(r))).catch(err => notice(err.message, true)) }, G.unlock)];
  });
  cosCard.append(el('h2', {}, G.cosTitle), el('p', { class: 'muted small' }, G.cosHelp), kindTabs,
    el('div', { class: 'row' }, cosSearch.input, allButton), cosSearch.results, ownedHead, el('table', { class: 'list' }, ownedBody));

  async function renderCosmetics() {
    kindTabs.querySelectorAll('button').forEach(b => b.classList.toggle('on', b.dataset.kind === cosKind));
    allButton.hidden = cosKind === 'furniture';
    const kind = cosKind;
    const list = (owned && owned[kind]) || [];
    ownedHead.textContent = G.owned(list.length);
    let names = new Map();
    try { names = (await catalog(kind)).byId; } catch (e) { /* ids only */ }
    if (kind !== cosKind) return;
    ownedBody.replaceChildren(...list.slice(0, 300).map(o => {
      const entry = names.get(o.id);
      const name = entry ? label(entry) : `#${o.id}`;
      const notes = [`ID ${o.id}`];
      if (kind === 'portrait' && entry) notes.push(G.portraitKinds[entry.type] || '');
      if (kind === 'furniture') notes.push(G.owned(o.count), o.placed ? G.placed(o.placed) : '');
      if (kind === 'title') notes.push(G.score(o.count, o.placed));
      if (o.endTime) notes.push(G.expires(stamp(o.endTime)));
      return el('tr', {}, el('td', { class: 'name' }, name, el('small', {}, notes.filter(Boolean).join(' · '))),
        el('td', {}, o.inUse ? el('span', { class: 'muted' }, G.inUse) : ''),
        el('td', { class: 'actions' }, el('button', { class: 'danger', disabled: o.inUse || (kind === 'furniture' && o.count === o.placed), onclick: e => {
          if (confirm(G.confirmRemove(name))) post('/player/cosmetic/remove', { kind, id: o.id }, e.target).then(() => notice(T.savedChange)).catch(err => notice(err.message, true));
        } }, G.remove)));
    }));
    cosSearch.refresh();
  }
  async function loadCosmetics(uid) {
    owned = (await api('GET', '/player/cosmetics?' + new URLSearchParams({ uid }))).owned;
    if (D.viewing() === uid) await renderCosmetics();
  }

  document.addEventListener('dbtool:player', e => {
    const { uid, fresh } = e.detail;
    if (fresh) { queue.clear(); attached.clear(); renderAttached(); itemSearch.clear(); attachSearch.clear(); cosSearch.clear(); owned = null; }
    renderQueue();
    const hasGame = D.player().hasInventory && D.player().hasCharacters;
    addSection.hidden = !D.player().hasInventory;
    cosCard.hidden = !hasGame;
    renderMails(uid).catch(err => mailList.replaceChildren(el('div', { class: 'error' }, err.message)));
    if (hasGame) loadCosmetics(uid).catch(err => ownedBody.replaceChildren(el('tr', {}, el('td', { class: 'error' }, err.message))));
  });
})();
