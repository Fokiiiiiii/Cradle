'use strict';
// "All data" on the player page: every document the server keeps for the player, field by field, including fields
// that are not stored yet. Builds on window.DbTool (app.js). Values travel as canonical Extended JSON, so an Int64 stays
// an Int64 and a large number never passes through a JavaScript number.
(() => {
  const D = window.DbTool;
  if (!D) return;
  const { T, api, el, busy } = D;
  const S = document.documentElement.lang === 'ja' ? {
    title: 'すべてのデータ', help: 'サーバーがこのプレイヤーについて保存しているものを、項目ごとに見て変えられます。灰色の項目はまだ保存されていない（既定値の）項目です。変更は「保存」を押すまで送られず、「変更履歴」から元に戻せます。',
    pick: '見るデータ', choose: '選んでください', filter: '項目名で探す（例: Level, items）', loading: '読み込み中…',
    pending: n => `未保存の変更 ${n} 件`, save: '保存', discard: '変更を取り消す', saved: '保存しました。「変更履歴」から元に戻せます。',
    reload: '開き直す', reloadNeeded: 'ほかで変更されています。「開き直す」を押して最新の内容から変更してください。',
    discardAsk: n => `未保存の変更が ${n} 件あります。取り消しますか？`, more: n => `さらに表示（残り ${n} 件）`,
    set: '設定', create: '作る', remove: '消す', removeField: '消す（既定値に戻る）', up: '上へ', down: '下へ', raw: 'JSON で編集',
    add: '追加', addKey: 'キーを追加', keyAsk: '追加するキー', hidden: '（パスワードなどは表示しません）', notStored: '未保存',
    rawTitle: p => `${p} を JSON で編集`, rawSave: 'この内容で保存', cancel: 'やめる', results: (n, more) => `${n} 件${more ? '（多すぎるので途中まで）' : ''}`,
    noResults: '見つかりませんでした。', items: n => `${n} 件`, fields: n => `${n} 項目`, idField: '変更できません', noDocs: 'このプレイヤーの保存データはありません。',
    badNumber: '整数で入力してください。', badDecimal: '数字で入力してください。', badDate: '日時は 2026-01-31T12:00:00Z の形で入力してください。',
    badOid: '24 桁の 16 進数で入力してください。', duplicateKey: 'そのキーはもうあります。',
    collections: {
      players: 'プレイヤー本体', inventory: '所持品', characters: 'キャラ・装備・コーデ', stages: 'ステージ記録', commander_data: '指揮官データ',
      big_world_mainline_data: '空中庭園（ビッグワールド）', race_data: 'レース', boss_activity_stories: 'ボスイベントのストーリー',
      boss_inshot_rank_entries: 'ランキング（ボス）', transfinite_tower_rank_entries: 'ランキング（超限の塔）',
      same_color_game_rank_entries: 'ランキング（同色ゲーム）', accounts: 'アカウント',
    },
    errors: {
      'bad-value': '値の形が合いません: ', 'not-loadable': 'この変更ではサーバーがデータを読めなくなるので保存しませんでした: ',
      'bad-path': 'その項目は見つかりません（開き直してください）: ', 'bad-op': '変更の形が正しくありません: ', 'too-many': '一度に保存できる変更が多すぎます。',
      'secret-field': 'パスワードとサインイン情報はここでは変えられません。', 'bad-collection': 'そのデータはここでは開けません。',
    },
  } : {
    title: 'All data', help: 'Everything the server stores for this player, field by field. Grey fields are not stored yet (they have their default value). Nothing is sent until you press Save, and every save can be undone from History.',
    pick: 'Data', choose: 'Choose one', filter: 'Find a field (e.g. Level, items)', loading: 'Loading…',
    pending: n => `${n} unsaved change(s)`, save: 'Save', discard: 'Discard changes', saved: 'Saved. You can undo it from History.',
    reload: 'Reopen', reloadNeeded: 'It was changed elsewhere. Press Reopen and make the change again on the latest data.',
    discardAsk: n => `Discard ${n} unsaved change(s)?`, more: n => `Show more (${n} left)`,
    set: 'Set', create: 'Create', remove: 'Remove', removeField: 'Remove (back to the default)', up: 'Up', down: 'Down', raw: 'Edit as JSON',
    add: 'Add', addKey: 'Add a key', keyAsk: 'Key to add', hidden: '(passwords and the like are not shown)', notStored: 'not stored',
    rawTitle: p => `Edit ${p} as JSON`, rawSave: 'Save this', cancel: 'Cancel', results: (n, more) => `${n} found${more ? ' (too many; showing the first ones)' : ''}`,
    noResults: 'Nothing found.', items: n => `${n} entries`, fields: n => `${n} fields`, idField: 'Cannot be changed', noDocs: 'Nothing is stored for this player.',
    badNumber: 'Enter a whole number.', badDecimal: 'Enter a number.', badDate: 'Enter a date like 2026-01-31T12:00:00Z.',
    badOid: 'Enter 24 hexadecimal digits.', duplicateKey: 'That key is already there.',
    collections: {
      players: 'Player', inventory: 'Items', characters: 'Characters, equipment, outfits', stages: 'Stage records', commander_data: 'Commander data',
      big_world_mainline_data: 'Big World', race_data: 'Race', boss_activity_stories: 'Boss event stories',
      boss_inshot_rank_entries: 'Ranking (boss)', transfinite_tower_rank_entries: 'Ranking (Transfinite Tower)',
      same_color_game_rank_entries: 'Ranking (same-colour game)', accounts: 'Account',
    },
    errors: {
      'bad-value': 'The value does not fit: ', 'not-loadable': 'Not saved: the server could not read the data after this change: ',
      'bad-path': 'That field was not found (reopen it): ', 'bad-op': 'The change is not valid: ', 'too-many': 'Too many changes to save at once.',
      'secret-field': 'Passwords and sign-in data are not changed here.', 'bad-collection': 'That data cannot be opened here.',
    },
  };
  Object.assign(T.errors, S.errors);

  const PAGE = 50;
  const MAX_RESULTS = 300;
  const view = document.querySelector('#playerView');
  const card = el('details', { class: 'card', id: 'treeCard' });
  view.insertBefore(card, document.querySelector('#accountCard'));

  let uid = null;
  let cur = null; // { c, id, version, doc, hidden, schema, ops, expanded, shown }
  const schemas = {};
  const names = { item: new Map(), character: new Map(), equip: new Map(), fashion: new Map(), stage: new Map() };
  const asking = { item: new Set(), character: new Set(), equip: new Set(), fashion: new Set(), stage: new Set() };

  const pick = el('select', { 'aria-label': S.pick });
  const filter = el('input', { type: 'search', placeholder: S.filter, autocomplete: 'off', spellcheck: 'false' });
  const status = el('div', { class: 'notice', hidden: true });
  const tree = el('div', { class: 'tree' });
  const count = el('span', { class: 'grow' });
  const saveButton = el('button', { class: 'primary' }, S.save);
  const discardButton = el('button', {}, S.discard);
  const reloadButton = el('button', { hidden: true }, S.reload);
  const bar = el('div', { class: 'tree-save', hidden: true }, count, reloadButton, discardButton, saveButton);
  card.append(el('summary', {}, el('h2', {}, S.title)), el('p', { class: 'muted' }, S.help),
    el('div', { class: 'row' }, pick, filter), status, tree, bar);

  function say(text, isError) {
    status.hidden = !text; status.textContent = text || ''; status.classList.toggle('error', !!isError);
  }

  // ---- canonical Extended JSON values ----
  const WRAPPERS = { $numberInt: 'int32', $numberLong: 'int64', $numberDouble: 'double', $numberDecimal: 'decimal', $date: 'date', $oid: 'objectid',
    $binary: 'binary', $timestamp: 'timestamp', $regularExpression: 'regex', $minKey: 'minkey', $maxKey: 'maxkey', $symbol: 'symbol', $code: 'code' };
  function kindOf(v) {
    if (v === undefined) return 'absent';
    if (v === null) return 'null';
    if (Array.isArray(v)) return 'array';
    if (typeof v === 'string') return 'string';
    if (typeof v === 'boolean') return 'bool';
    if (typeof v === 'object') {
      const keys = Object.keys(v);
      if (keys.length === 1 && WRAPPERS[keys[0]]) return WRAPPERS[keys[0]];
      return 'object';
    }
    return 'other';
  }
  const isNumberKind = k => k === 'int32' || k === 'int64' || k === 'double' || k === 'decimal';
  const isComplex = k => k === 'object' || k === 'array';
  function textOf(v) {
    switch (kindOf(v)) {
      case 'int32': return v.$numberInt;
      case 'int64': return v.$numberLong;
      case 'double': return v.$numberDouble;
      case 'decimal': return v.$numberDecimal;
      case 'date': {
        const ms = typeof v.$date === 'object' ? Number(v.$date.$numberLong) : Date.parse(v.$date);
        const d = new Date(ms);
        return isNaN(d.getTime()) ? JSON.stringify(v.$date) : d.toISOString();
      }
      case 'objectid': return v.$oid;
      case 'string': return v;
      case 'bool': return String(v);
      case 'null': return 'null';
      default: return JSON.stringify(v);
    }
  }
  function make(kind, text) {
    const t = String(text).trim();
    switch (kind) {
      case 'int32': case 'int64':
        if (!/^-?\d+$/.test(t)) throw new Error(S.badNumber);
        return kind === 'int32' ? { $numberInt: String(BigInt(t)) } : { $numberLong: String(BigInt(t)) };
      case 'double': {
        const n = Number(t);
        if (t === '' || isNaN(n)) throw new Error(S.badDecimal);
        const text = String(n);
        return { $numberDouble: Number.isInteger(n) && !/e/i.test(text) ? text + '.0' : text };
      }
      case 'decimal':
        if (t === '' || isNaN(Number(t))) throw new Error(S.badDecimal);
        return { $numberDecimal: t };
      case 'date': {
        const ms = Date.parse(t);
        if (isNaN(ms)) throw new Error(S.badDate);
        return { $date: { $numberLong: String(ms) } };
      }
      case 'objectid':
        if (!/^[0-9a-fA-F]{24}$/.test(t)) throw new Error(S.badOid);
        return { $oid: t.toLowerCase() };
      case 'bool': return t === 'true';
      default: return String(text);
    }
  }
  function newObjectId() {
    const hex = n => Array.from(crypto.getRandomValues(new Uint8Array(n)), b => b.toString(16).padStart(2, '0')).join('');
    return { $oid: Math.floor(Date.now() / 1000).toString(16).padStart(8, '0') + hex(8) };
  }
  // Relaxed JSON for the raw editor: numbers are written from their text, so nothing is rounded on the way.
  function relaxed(v, indent) {
    const pad = n => '\n' + '  '.repeat(n);
    const out = (x, d) => {
      const k = kindOf(x);
      switch (k) {
        case 'int32': case 'int64': return textOf(x);
        case 'double': {
          const s = x.$numberDouble;
          if (!isFinite(Number(s))) return JSON.stringify(x);
          return /[.eE]/.test(s) ? s : s + '.0';
        }
        case 'date': return JSON.stringify({ $date: textOf(x) });
        case 'array':
          if (!x.length) return '[]';
          return '[' + x.map(i => (indent ? pad(d + 1) : '') + out(i, d + 1)).join(',') + (indent ? pad(d) : '') + ']';
        case 'object': {
          const keys = Object.keys(x);
          if (!keys.length) return '{}';
          return '{' + keys.map(key => (indent ? pad(d + 1) : '') + JSON.stringify(key) + ': ' + out(x[key], d + 1)).join(',') + (indent ? pad(d) : '') + '}';
        }
        default: return JSON.stringify(x);
      }
    };
    return out(v, 0);
  }

  // ---- the schema ----
  const typeOf = node => node && node.kind === 'object' && node.type ? cur.schema.types[node.type] : null;
  const pairNode = node => ({ kind: 'pair', key: node.key, value: node.value });
  function childNode(node, segment) {
    if (!node) return null;
    switch (node.kind) {
      case 'object': {
        const type = typeOf(node);
        const field = type && type.fields.find(f => f.name === segment);
        return field ? field.node : null;
      }
      case 'map': return node.rep === 'document' ? node.value : pairNode(node);
      case 'array': return node.item;
      case 'pair': return segment === 'k' ? node.key : segment === 'v' ? node.value : null;
      default: return null;
    }
  }
  function fieldOf(node, name) {
    const type = typeOf(node);
    return type ? type.fields.find(f => f.name === name) : null;
  }
  function defaultFor(node, field) {
    // A model default of null says "nothing yet"; setting the field means giving it a value, so start from an empty one.
    if (field && field.default != null && field.default !== 'null') return JSON.parse(field.default);
    switch (node && node.kind) {
      case 'int32': return { $numberInt: '0' };
      case 'int64': return { $numberLong: '0' };
      case 'double': return { $numberDouble: '0.0' };
      case 'decimal': return { $numberDecimal: '0' };
      case 'bool': return false;
      case 'string': return '';
      case 'date': return { $date: { $numberLong: '0' } };
      case 'objectid': return newObjectId();
      case 'enum': {
        const first = node.values && node.values[0];
        if (!first) return { $numberInt: '0' };
        return node.stored === 'string' ? first.name : node.stored === 'int64' ? { $numberLong: String(first.value) } : { $numberInt: String(first.value) };
      }
      case 'object': return {};
      case 'array': return [];
      case 'map': return node.rep === 'document' ? {} : [];
      case 'pair': return { k: defaultFor(node.key), v: defaultFor(node.value) };
      default: return null;
    }
  }
  const editKind = (node, value) => {
    const k = kindOf(value);
    if (node && node.kind === 'enum') return 'enum';
    if (k !== 'absent' && k !== 'null') return k;
    return node ? node.kind : 'string';
  };

  // ---- pending changes ----
  function at(path) {
    let v = cur.doc;
    for (const s of path) { if (v == null) return undefined; v = v[s]; }
    return v;
  }
  function applyLocal(op) {
    const parent = at(op.path.slice(0, -1));
    const last = op.path[op.path.length - 1];
    switch (op.op) {
      case 'set': parent[last] = op.local; break;
      case 'unset': if (Array.isArray(parent)) parent.splice(last, 1); else delete parent[last]; break;
      case 'insert': parent.splice(last, 0, op.local); break;
      case 'move': { const [x] = parent.splice(last, 1); parent.splice(op.to, 0, x); break; }
    }
  }
  function change(op, structural) {
    if (op.local !== undefined) op.value = JSON.stringify(op.local);
    cur.ops.push(op);
    applyLocal(op);
    updateBar();
    if (structural) render();
  }
  function updateBar() {
    bar.hidden = !cur || !cur.ops.length;
    if (cur) count.textContent = S.pending(cur.ops.length);
  }

  // ---- rendering ----
  const pathKey = path => JSON.stringify(path);
  const label = (node, value) => {
    if (!node || !node.label || !isNumberKind(kindOf(value))) return null;
    const id = textOf(value);
    const span = el('span', { class: 'tl' });
    const known = names[node.label].get(id);
    if (known !== undefined) span.textContent = known;
    else { asking[node.label].add(id); span.dataset.kind = node.label; span.dataset.id = id; }
    return span;
  };
  let namesTimer = 0;
  function askNames() {
    clearTimeout(namesTimer);
    namesTimer = setTimeout(async () => {
      for (const kind of Object.keys(asking)) {
        const ids = [...asking[kind]].filter(id => !names[kind].has(id)).slice(0, 400);
        asking[kind].clear();
        if (!ids.length) continue;
        try {
          const found = (await api('GET', '/tree/names?' + new URLSearchParams({ kind, ids: ids.join(',') }))).names;
          ids.forEach(id => names[kind].set(id, found[id] || ''));
          tree.querySelectorAll(`.tl[data-kind="${kind}"]`).forEach(s => { if (names[kind].has(s.dataset.id)) s.textContent = names[kind].get(s.dataset.id); });
        } catch (e) { /* names are only a help */ }
      }
    }, 120);
  }

  function editor(path, value, node) {
    const kind = editKind(node, value);
    const commit = local => change({ op: 'set', path, local }, false);
    if (path.length === 1 && path[0] === '_id') return el('span', { class: 'mono', title: S.idField }, textOf(value));
    if (kind === 'enum') {
      const select = el('select', {});
      const stored = node.stored;
      const current = kindOf(value) === 'string' ? value : value == null ? null : textOf(value);
      for (const v of node.values || []) {
        const opt = el('option', { value: v.name }, `${v.name} (${v.value})`);
        if (current === v.name || current === String(v.value)) opt.selected = true;
        select.append(opt);
      }
      if (current != null && ![...select.options].some(o => o.selected)) select.prepend(el('option', { value: '', selected: true }, String(current)));
      select.addEventListener('change', () => {
        const v = node.values.find(x => x.name === select.value);
        if (v) commit(stored === 'string' ? v.name : stored === 'int64' ? { $numberLong: String(v.value) } : { $numberInt: String(v.value) });
      });
      return select;
    }
    if (kind === 'bool') {
      const box = el('input', { type: 'checkbox' });
      box.checked = value === true;
      box.addEventListener('change', () => commit(box.checked));
      return box;
    }
    if (['int32', 'int64', 'double', 'decimal', 'string', 'date', 'objectid'].includes(kind)) {
      const numeric = isNumberKind(kind);
      const input = el('input', { class: numeric ? 'num' : 'text', inputmode: numeric ? 'decimal' : null, spellcheck: 'false', autocomplete: 'off' });
      input.value = value == null ? '' : textOf(value);
      input.addEventListener('change', () => {
        try { commit(make(kind, input.value)); input.classList.remove('bad'); }
        catch (e) { input.classList.add('bad'); say(e.message, true); }
      });
      return input;
    }
    return el('span', { class: 'mono muted' }, textOf(value));
  }

  function summaryOf(value, node) {
    if (Array.isArray(value)) return S.items(value.length);
    if (value && typeof value === 'object') return S.fields(Object.keys(value).length);
    return '';
  }

  function keyText(segment, node, value) {
    // An entry of a { k, v } map is named by its key.
    if (node && node.kind === 'pair' && value && typeof value === 'object' && 'k' in value) return textOf(value.k);
    return typeof segment === 'number' ? `[${segment}]` : segment;
  }

  function actions(path, value, node, container) {
    const out = el('span', { class: 'acts' });
    const isId = path.length === 1 && path[0] === '_id';
    if (isId) return out;
    out.append(el('button', { class: 'mini', title: S.raw, 'aria-label': S.raw, onclick: () => rawEdit(path, value, node) }, '{ }'));
    if (Array.isArray(container)) {
      const i = path[path.length - 1];
      if (i > 0) out.append(el('button', { class: 'mini', title: S.up, 'aria-label': S.up, onclick: () => change({ op: 'move', path, to: i - 1 }, true) }, '↑'));
      if (i < container.length - 1) out.append(el('button', { class: 'mini', title: S.down, 'aria-label': S.down, onclick: () => change({ op: 'move', path, to: i + 1 }, true) }, '↓'));
    }
    out.append(el('button', { class: 'mini danger', title: Array.isArray(container) ? S.remove : S.removeField, 'aria-label': S.remove,
      onclick: () => change({ op: 'unset', path }, true) }, '×'));
    return out;
  }

  function adder(path, value, node) {
    if (Array.isArray(value) && (!node || node.kind === 'array' || node.kind === 'any')) {
      const item = node && node.kind === 'array' ? node.item : null;
      return el('button', { class: 'mini', onclick: () => change({ op: 'insert', path: path.concat(value.length), local: defaultFor(item) }, true) }, '+ ' + S.add);
    }
    if (node && node.kind === 'map') {
      return el('button', { class: 'mini', onclick: () => {
        const text = prompt(S.keyAsk);
        if (text == null || text.trim() === '') return;
        try {
          if (node.rep === 'document') {
            if (value && Object.prototype.hasOwnProperty.call(value, text.trim())) { say(S.duplicateKey, true); return; }
            if (node.key && isNumberKind(node.key.kind) && !/^-?\d+$/.test(text.trim())) throw new Error(S.badNumber);
            change({ op: 'set', path: path.concat(text.trim()), local: defaultFor(node.value) }, true);
          } else {
            const key = make(node.key ? node.key.kind : 'string', text);
            if ((value || []).some(e => e && textOf(e.k) === textOf(key))) { say(S.duplicateKey, true); return; }
            change({ op: 'insert', path: path.concat((value || []).length), local: { k: key, v: defaultFor(node.value) } }, true);
          }
        } catch (e) { say(e.message, true); }
      } }, '+ ' + S.addKey);
    }
    return null;
  }

  // One row; complex values get a toggle and render their children only when opened.
  function row(path, segment, value, node, field, container, full) {
    const kind = kindOf(value);
    const name = full ? path.map(s => typeof s === 'number' ? `[${s}]` : s).join('.') : keyText(segment, node, value);
    const line = el('div', { class: 'tline' });
    const wrap = el('div', { class: 'tnode' + (kind === 'absent' ? ' absent' : '') }, line);
    const keyEl = el('span', { class: 'tkey', title: field && field.member && field.member !== field.name ? field.member : null }, name);
    const tag = el('span', { class: 'ttag' }, node && node.kind !== 'any' ? (node.kind === 'map' ? 'map' : node.kind) : kind);
    if (kind === 'absent') {
      line.append(keyEl, tag, el('span', { class: 'muted small' }, S.notStored + (field && field.default != null && field.default.length < 60 ? ' · ' + textOf(JSON.parse(field.default)) : '')),
        el('button', { class: 'mini', onclick: () => change({ op: 'set', path, local: defaultFor(node, field) }, true) }, '+ ' + S.set));
      return wrap;
    }
    // A { k, v } entry whose value is plain is edited in place; a complex one opens straight to its value.
    if (node && node.kind === 'pair' && value && typeof value === 'object' && 'v' in value) {
      const vKind = kindOf(value.v);
      if (!isComplex(vKind)) {
        line.append(keyEl, label(node.key, value.k) || '', editor(path.concat('v'), value.v, node.value), label(node.value, value.v) || '', actions(path, value, node, container));
        return wrap;
      }
      tag.textContent = node.value && node.value.kind !== 'any' ? node.value.kind : vKind;
      return complexRow(wrap, line, keyEl, tag, path.concat('v'), value.v, node.value, path, value, node, container);
    }
    if (isComplex(kind)) return complexRow(wrap, line, keyEl, tag, path, value, node, path, value, node, container);
    if (kind === 'null' && node && (isComplex(node.kind) || node.kind === 'map')) {
      line.append(keyEl, tag, el('span', { class: 'muted' }, 'null'),
        el('button', { class: 'mini', onclick: () => change({ op: 'set', path, local: defaultFor(node, field) }, true) }, '+ ' + S.create), actions(path, value, node, container));
      return wrap;
    }
    line.append(keyEl, tag, editor(path, value, node), label(node, value) || '', actions(path, value, node, container));
    return wrap;
  }

  function complexRow(wrap, line, keyEl, tag, path, value, node, ownPath, ownValue, ownNode, container) {
    const key = pathKey(path);
    const open = cur.expanded.has(key);
    const toggle = el('button', { class: 'mini toggle', 'aria-expanded': String(open) }, open ? '▾' : '▸');
    const kids = el('div', { class: 'tkids', hidden: !open });
    const show = () => { kids.replaceChildren(...children(path, value, node)); kids.append(adder(path, value, node) || ''); askNames(); };
    toggle.addEventListener('click', () => {
      const now = !cur.expanded.has(key);
      if (now) cur.expanded.add(key); else cur.expanded.delete(key);
      toggle.textContent = now ? '▾' : '▸'; toggle.setAttribute('aria-expanded', String(now));
      kids.hidden = !now;
      if (now) show(); else kids.replaceChildren();
    });
    keyEl.addEventListener('click', () => toggle.click());
    keyEl.classList.add('clickable');
    line.append(toggle, keyEl, tag, el('span', { class: 'muted small' }, summaryOf(value, node)), actions(ownPath, ownValue, ownNode, container));
    wrap.append(kids);
    if (open) show();
    return wrap;
  }

  function children(path, value, node) {
    const out = [];
    if (Array.isArray(value)) {
      const key = pathKey(path);
      const limit = cur.shown.get(key) || PAGE;
      const item = node && (node.kind === 'array' ? node.item : node.kind === 'map' ? pairNode(node) : null);
      value.slice(0, limit).forEach((v, i) => out.push(row(path.concat(i), i, v, item, null, value)));
      if (value.length > limit) {
        out.push(el('button', { class: 'mini', onclick: () => { cur.shown.set(key, limit + 200); render(); } }, S.more(value.length - limit)));
      }
      return out;
    }
    const type = typeOf(node);
    const seen = new Set();
    for (const name of Object.keys(value)) {
      seen.add(name);
      const field = type ? type.fields.find(f => f.name === name) : null;
      out.push(row(path.concat(name), name, value[name], field ? field.node : childNode(node, name), field, value));
    }
    if (type) {
      for (const field of type.fields) {
        if (seen.has(field.name)) continue;
        if (field.secret) continue;
        out.push(row(path.concat(field.name), field.name, undefined, field.node, field, value));
      }
    }
    if (path.length === 0 && cur.hidden.length) out.push(el('div', { class: 'tnode muted small' }, cur.hidden.join(', ') + ' ' + S.hidden));
    return out;
  }

  // Everything whose path matches the search, as a flat list.
  function search(q) {
    const found = [];
    let more = false;
    const walk = (path, value, node, field, container) => {
      if (found.length >= MAX_RESULTS) { more = true; return; }
      const name = path.map(s => typeof s === 'number' ? `[${s}]` : s).join('.');
      if (path.length && name.toLowerCase().includes(q)) found.push([path, value, node, field, container]);
      const kind = kindOf(value);
      if (kind === 'array') {
        const item = node && (node.kind === 'array' ? node.item : node.kind === 'map' ? pairNode(node) : null);
        value.forEach((v, i) => walk(path.concat(i), v, item, null, value));
      } else if (kind === 'object') {
        const type = typeOf(node);
        for (const key of Object.keys(value)) {
          const f = type ? type.fields.find(x => x.name === key) : null;
          walk(path.concat(key), value[key], f ? f.node : childNode(node, key), f, value);
        }
        if (type) for (const f of type.fields) if (!(f.name in value) && !f.secret) walk(path.concat(f.name), undefined, f.node, f, value);
      }
    };
    walk([], cur.doc, { kind: 'object', type: cur.schema.root }, null, null);
    return { found, more };
  }

  function render() {
    if (!cur) { tree.replaceChildren(); updateBar(); return; }
    const q = filter.value.trim().toLowerCase();
    if (q) {
      const { found, more } = search(q);
      tree.replaceChildren(el('div', { class: 'muted small' }, found.length ? S.results(found.length, more) : S.noResults),
        ...found.map(([path, value, node, field, container]) => row(path, path[path.length - 1], value, node, field, container, true)));
    } else {
      tree.replaceChildren(...children([], cur.doc, { kind: 'object', type: cur.schema.root }));
    }
    updateBar();
    askNames();
  }
  let filterTimer = 0;
  filter.addEventListener('input', () => { clearTimeout(filterTimer); filterTimer = setTimeout(render, 200); });

  // ---- raw JSON for one value ----
  const rawDialog = el('dialog', { class: 'tree-raw' });
  const rawTitle = el('strong', {});
  const rawText = el('textarea', { spellcheck: 'false' });
  const rawError = el('div', { class: 'error' });
  const rawSave = el('button', { class: 'primary' }, S.rawSave);
  rawDialog.append(el('div', { class: 'editor' }, el('div', { class: 'row' }, rawTitle), rawText, rawError,
    el('div', { class: 'row' }, rawSave, el('button', { onclick: () => rawDialog.close() }, S.cancel))));
  document.body.append(rawDialog);
  let rawPath = null;
  function rawEdit(path, value) {
    rawPath = path;
    rawTitle.textContent = S.rawTitle(path.map(s => typeof s === 'number' ? `[${s}]` : s).join('.'));
    rawText.value = relaxed(value, true);
    rawError.textContent = '';
    rawDialog.showModal();
  }
  // A raw edit is saved at once with the pending changes: the server turns it into the stored types.
  rawSave.addEventListener('click', () => busy(rawSave, async () => {
    const op = { op: 'set', path: rawPath, value: rawText.value };
    if (await save([op])) rawDialog.close();
    else rawError.textContent = status.textContent;
  }));

  // ---- loading and saving ----
  async function save(extra) {
    const ops = cur.ops.concat(extra || []);
    if (!ops.length) return true;
    say('');
    try {
      const r = await api('POST', '/tree/apply', { c: cur.c, id: cur.id, version: cur.version, ops: ops.map(o => ({ op: o.op, path: o.path, value: o.value, to: o.to })) });
      Object.assign(cur, { doc: JSON.parse(r.json), version: r.version, hidden: r.hidden || [], ops: [] });
      render();
      say(S.saved);
      setTimeout(() => { if (status.textContent === S.saved) say(''); }, 4000);
      D.openPlayer(uid, true).catch(() => {});
      return true;
    } catch (e) {
      if (e.code === 'changed-since') { say(S.reloadNeeded, true); reloadButton.hidden = false; }
      else say(e.message, true);
      return false;
    }
  }
  saveButton.addEventListener('click', () => busy(saveButton, () => save()));
  discardButton.addEventListener('click', () => { if (cur && cur.ops.length && confirm(S.discardAsk(cur.ops.length))) openDoc(cur.c, cur.id).catch(e => say(e.message, true)); });
  reloadButton.addEventListener('click', () => { if (cur) { say(''); openDoc(cur.c, cur.id, true).catch(e => say(e.message, true)); } });

  async function schemaOf(c) {
    if (!schemas[c]) schemas[c] = api('GET', '/tree/schema?' + new URLSearchParams({ c })).then(r => r.schema).catch(e => { delete schemas[c]; throw e; });
    return schemas[c];
  }

  async function openDoc(c, id, keepView) {
    if (!keepView) tree.replaceChildren(el('div', { class: 'muted' }, S.loading));
    const [schema, doc] = await Promise.all([schemaOf(c), api('GET', '/tree/doc?' + new URLSearchParams({ c, id }))]);
    const same = cur && cur.c === c && cur.id === id;
    cur = {
      c, id, schema, version: doc.version, doc: JSON.parse(doc.json), hidden: doc.hidden || [], ops: [],
      expanded: same || keepView ? cur.expanded : new Set(), shown: same || keepView ? cur.shown : new Map(),
    };
    reloadButton.hidden = true;
    if (!keepView) say('');
    render();
  }

  async function loadList(keepOpen) {
    const items = (await api('GET', '/tree/documents?' + new URLSearchParams({ uid }))).items;
    const options = items.map(d => el('option', { value: JSON.stringify([d.collection, d.id]) },
      `${S.collections[d.collection] || d.collection} · ${d.summary}`));
    pick.replaceChildren(el('option', { value: '' }, items.length ? S.choose : S.noDocs), ...options);
    if (keepOpen && cur) {
      const value = JSON.stringify([cur.c, cur.id]);
      if ([...pick.options].some(o => o.value === value)) pick.value = value;
    }
  }
  pick.addEventListener('change', () => {
    if (cur && cur.ops.length && !confirm(S.discardAsk(cur.ops.length))) {
      pick.value = JSON.stringify([cur.c, cur.id]);
      return;
    }
    if (!pick.value) { cur = null; render(); return; }
    const [c, id] = JSON.parse(pick.value);
    openDoc(c, id).catch(e => say(e.message, true));
  });

  let loadedFor = null;
  card.addEventListener('toggle', () => {
    if (card.open && uid !== null && loadedFor !== uid) {
      loadedFor = uid;
      loadList(false).catch(e => say(e.message, true));
    }
  });

  document.addEventListener('dbtool:player', e => {
    const { uid: next, fresh } = e.detail;
    if (fresh) {
      uid = next; cur = null; loadedFor = null; filter.value = '';
      pick.replaceChildren(); tree.replaceChildren(); say(''); updateBar();
      if (card.open) { loadedFor = uid; loadList(false).catch(err => say(err.message, true)); }
      return;
    }
    // Another card changed the player: refresh the list, and the open document when nothing is pending here.
    if (!card.open || loadedFor !== uid) return;
    loadList(true).catch(() => {});
    if (cur && !cur.ops.length) openDoc(cur.c, cur.id, true).catch(() => {});
  });
})();
