'use strict';
// Stage records and account deletion on the player page, and the server settings tab. Builds on window.DbTool (app.js).
(() => {
  const D = window.DbTool;
  if (!D) return;
  const { T, api, el, busy, fail, notice } = D;
  const S = document.documentElement.lang === 'ja' ? {
    stages: 'ステージ', stagesHelp: 'クリア記録だけを変えます。報酬・宝箱・イベントの進み具合は付きません。',
    main: n => n === 0 ? 'プロローグ' : `第${n}章`, extra: n => `外伝 ${n}`, diff: { 1: 'ノーマル', 2: 'ハード', 3: 'ヴァリアント' },
    clearChapter: 'この章を全部クリア', clearAll: 'すべてクリア（stage all）', others: '章に入っていない記録',
    cleared: 'クリア', notCleared: '未クリア', stars: '星', removeRecord: '記録を消す', addStage: 'ステージを追加',
    searchStage: 'ステージ名・ID で探す', noStages: 'このプレイヤーはまだゲームに入っていないため、ステージの記録はありません。',
    records: n => `記録 ${n} 件`, progress: (a, b) => `${a} / ${b}`,
    confirmAll: 'すべてのクリア記録を、通常ステージの星3クリアに置き換えますか？今の記録は消えます。「変更履歴」から元に戻せます。',
    confirmChapter: n => `${n} のステージを全部、星3でクリア済みにしますか？「変更履歴」から元に戻せます。`,
    confirmRemoveStage: n => `「${n}」の記録を消しますか？「変更履歴」から元に戻せます。`,
    dangerZone: 'アカウントの削除', deleteHelp: 'このアカウントとプレイヤーのデータを全部消します。消す前にデータベース全体を自動でバックアップします。元に戻すには、そのバックアップを「バックアップ」から戻してください。',
    typeName: n => `確認のため、アカウント名「${n}」を入力してください`, deleteAccount: 'アカウントを削除',
    confirmDeleteAccount: (u, n) => `UID ${u}（${n}）を削除します。よろしいですか？`,
    deletedAccount: r => `削除しました。バックアップ: ${r.backup}`,
    tabSettings: '設定', serverSettings: 'サーバーの設定', settingsHelp: '変更はサーバーを再起動したあとに反映されます。',
    verboseLevel: '記録の詳しさ', skipGuides: '共通のチュートリアルを飛ばす', clientLogs: 'ゲームの記録をサーバーに保存する', save: '保存',
    settingsSaved: '保存しました。サーバーを再起動すると反映されます。', settingsFiles: f => `保存先: ${f.join('、')}`,
    deleteAccountAction: 'アカウント削除', noUndo: 'バックアップから戻す',
    errors: {
      'bad-stage': 'そのステージはありません。', 'bad-stars': '星は 0〜3 です。', 'bad-chapter': 'その章はありません。',
      'no-account': 'そのアカウントはありません。', 'confirm-mismatch': 'アカウント名が一致しません。',
      'selected-account': 'スマホで遊ぶアカウントに選ばれています。起動ツールで別のアカウントに切り替えてから削除してください。',
      'in-guild': 'このプレイヤーは指揮局に入っているか申請中です。ゲーム内で抜けてから削除してください。',
      'use-backup': 'アカウントの削除は、削除前のバックアップを戻すことで元に戻します。',
      'setting-not-editable': 'その設定はここでは変えられません。', 'bad-setting': '設定の値が正しくありません。',
      'no-config': 'サーバーの設定ファイルが見つかりません。', 'bad-config': 'サーバーの設定ファイルが壊れています。手で直してください。',
      missing: '変更がありません。',
    },
  } : {
    stages: 'Stages', stagesHelp: 'Only clear records change. Rewards, treasures and event progress are not granted.',
    main: n => n === 0 ? 'Prologue' : `Chapter ${n}`, extra: n => `Side story ${n}`, diff: { 1: 'Normal', 2: 'Hard', 3: 'Variation' },
    clearChapter: 'Clear the whole chapter', clearAll: 'Clear everything (stage all)', others: 'Records outside the chapters',
    cleared: 'Cleared', notCleared: 'Not cleared', stars: 'Stars', removeRecord: 'Remove record', addStage: 'Add a stage',
    searchStage: 'Search stages by name or ID', noStages: 'This player has not entered the game yet, so there are no stage records.',
    records: n => `${n} records`, progress: (a, b) => `${a} / ${b}`,
    confirmAll: 'Replace every clear record with a 3-star clear of each ordinary stage? Current records are removed. You can undo it from History.',
    confirmChapter: n => `Mark every stage of ${n} cleared with 3 stars? You can undo it from History.`,
    confirmRemoveStage: n => `Remove the record of "${n}"? You can undo it from History.`,
    dangerZone: 'Delete the account', deleteHelp: 'Removes this account and all of its player data. The whole database is backed up first; to undo, restore that backup from Backups.',
    typeName: n => `To confirm, type the account name "${n}"`, deleteAccount: 'Delete account',
    confirmDeleteAccount: (u, n) => `Delete UID ${u} (${n})?`,
    deletedAccount: r => `Deleted. Backup: ${r.backup}`,
    tabSettings: 'Settings', serverSettings: 'Server settings', settingsHelp: 'Changes apply after the server restarts.',
    verboseLevel: 'Log detail', skipGuides: 'Skip the common tutorial', clientLogs: 'Save game logs on the server', save: 'Save',
    settingsSaved: 'Saved. Restart the server to apply it.', settingsFiles: f => `Saved to: ${f.join(', ')}`,
    deleteAccountAction: 'Account deleted', noUndo: 'Restore the backup',
    errors: {
      'bad-stage': 'There is no such stage.', 'bad-stars': 'Stars are 0 to 3.', 'bad-chapter': 'There is no such chapter.',
      'no-account': 'There is no such account.', 'confirm-mismatch': 'The account name does not match.',
      'selected-account': 'The phone plays with this account. Switch to another account in the launcher first.',
      'in-guild': 'This player is in a guild or has a request open. Leave it in the game first.',
      'use-backup': 'An account deletion is undone by restoring the backup taken before it.',
      'setting-not-editable': 'That setting cannot be changed here.', 'bad-setting': 'That value is not valid.',
      'no-config': 'The server settings file was not found.', 'bad-config': 'The server settings file is broken; fix it by hand.',
      missing: 'Nothing changed.',
    },
  };
  Object.assign(T.errors, S.errors);
  T.actions['delete-account'] = S.deleteAccountAction;
  T.noUndo = Object.assign(T.noUndo || {}, { 'delete-account': S.noUndo });
  document.querySelectorAll('#settings [data-t], #tabs [data-t="tabSettings"]').forEach(n => { if (typeof S[n.dataset.t] === 'string') n.textContent = S[n.dataset.t]; });

  const $ = s => document.querySelector(s);
  const view = $('#playerView');

  // ---- stages ----
  const stageCard = el('div', { class: 'card', id: 'stageCard' });
  const accountCard = el('div', { class: 'card danger-zone', id: 'accountCard' });
  view.append(stageCard, accountCard);

  const chapterName = c => (c.kind === 'main' ? S.main(c.number) : S.extra(c.number)) + ' · ' + (S.diff[c.difficulty] || c.difficulty);

  async function write(path, body, button) {
    notice('');
    const run = async () => {
      try {
        await api('POST', path, Object.assign({ uid: D.viewing() }, body));
        await D.openPlayer(D.viewing(), true);
        notice(T.savedChange);
      } catch (e) { notice(e.message, true); }
    };
    return button ? busy(button, run) : run();
  }

  function stageRow(s) {
    const stars = el('select', { 'aria-label': S.stars },
      ...[3, 2, 1, 0].map(n => el('option', { value: n, selected: s.cleared && s.stars === n }, '★'.repeat(n) || '☆0')));
    if (!s.cleared) stars.value = '3';
    return el('tr', {},
      el('td', { class: 'name' }, s.name, el('small', {}, s.id)),
      el('td', {}, s.cleared ? S.cleared : el('span', { class: 'muted' }, S.notCleared)),
      el('td', { class: 'actions' },
        el('form', { onsubmit: e => { e.preventDefault(); write('/player/stage', { id: s.id, cleared: true, stars: Number(stars.value) }, e.submitter); } },
          stars, el('button', {}, s.cleared ? T.set : S.cleared)),
        s.cleared ? el('button', { class: 'danger', onclick: e => { if (confirm(S.confirmRemoveStage(s.name))) write('/player/stage', { id: s.id, cleared: false }, e.target); } }, S.removeRecord) : ''));
  }

  function renderStages(data) {
    const open = new Set([...stageCard.querySelectorAll('details[open]')].map(d => d.dataset.key));
    const head = el('div', { class: 'row' }, el('h2', { class: 'grow' }, S.stages), el('span', { class: 'muted' }, S.records(data.records)));
    if (!data.hasStages) { stageCard.replaceChildren(head, el('p', { class: 'muted' }, S.noStages)); return; }
    const all = el('button', { class: 'danger', onclick: e => { if (confirm(S.confirmAll)) write('/player/stages/all', {}, e.target); } }, S.clearAll);
    const groups = data.chapters.filter(c => c.total > 0).map(c => {
      const d = el('details', { 'data-key': c.key, open: open.has(c.key) },
        el('summary', {}, el('span', { class: 'grow' }, chapterName(c)), el('span', { class: c.cleared === c.total ? 'muted' : '' }, S.progress(c.cleared, c.total))));
      d.addEventListener('toggle', () => {
        if (!d.open || d.querySelector('table')) return;
        d.append(el('div', { class: 'row' }, c.cleared < c.total
            ? el('button', { onclick: e => { if (confirm(S.confirmChapter(chapterName(c)))) write('/player/stages/chapter', { chapter: c.key }, e.target); } }, S.clearChapter) : ''),
          el('table', { class: 'list' }, el('tbody', {}, ...c.stages.map(stageRow))));
      });
      if (open.has(c.key)) d.dispatchEvent(new Event('toggle'));
      return d;
    });
    const others = data.others.length ? el('details', { 'data-key': 'others', open: open.has('others') },
      el('summary', {}, el('span', { class: 'grow' }, S.others), el('span', {}, data.others.length)),
      el('table', { class: 'list' }, el('tbody', {}, ...data.others.map(stageRow)))) : '';
    const search = el('input', { type: 'search', placeholder: S.searchStage, autocomplete: 'off' });
    const results = el('div', { class: 'results' });
    let seq = 0;
    search.addEventListener('input', async () => {
      const q = search.value.trim(); const mine = ++seq;
      if (!q) { results.replaceChildren(); return; }
      try {
        const found = (await api('GET', '/stages/search?' + new URLSearchParams({ q }))).items;
        if (mine !== seq) return;
        results.replaceChildren(...found.map(s => el('div', { class: 'hit' }, el('span', {}, s.name, el('small', {}, s.id)),
          el('button', { onclick: e => write('/player/stage', { id: s.id, cleared: true, stars: 3 }, e.target) }, T.add))));
      } catch (e) { if (mine === seq) results.replaceChildren(el('div', { class: 'error' }, e.message)); }
    });
    stageCard.replaceChildren(head, el('p', { class: 'muted' }, S.stagesHelp), el('div', { class: 'row' }, all),
      el('div', { class: 'chapters' }, ...groups), others,
      el('div', { class: 'picker' }, el('h3', {}, S.addStage), search, results));
  }

  // ---- account deletion ----
  async function renderAccount(uid) {
    const account = (await api('GET', '/players')).items.find(p => p.uid === uid);
    if (!account || !account.username) { accountCard.replaceChildren(); accountCard.hidden = true; return; }
    accountCard.hidden = false;
    const input = el('input', { autocomplete: 'off', spellcheck: 'false', 'aria-label': S.typeName(account.username) });
    const button = el('button', { class: 'danger', disabled: true }, S.deleteAccount);
    input.addEventListener('input', () => { button.disabled = input.value !== account.username; });
    button.addEventListener('click', () => {
      if (!confirm(S.confirmDeleteAccount(uid, account.username))) return;
      busy(button, async () => {
        try {
          const r = (await api('POST', '/accounts/delete', { uid, confirm: input.value })).result;
          alert(S.deletedAccount(r));
          document.querySelector('#playerBack').click();
        } catch (e) { notice(e.message, true); }
      });
    });
    accountCard.replaceChildren(el('h2', {}, S.dangerZone), el('p', { class: 'muted' }, S.deleteHelp),
      el('label', { class: 'stack' }, el('span', { class: 'muted' }, S.typeName(account.username)), input), el('div', { class: 'row' }, button));
  }

  document.addEventListener('dbtool:player', e => {
    const { uid, fresh } = e.detail;
    if (fresh) stageCard.replaceChildren(el('h2', {}, S.stages));
    api('GET', '/player/stages?' + new URLSearchParams({ uid })).then(r => { if (D.viewing() === uid) renderStages(r.stages); })
      .catch(err => stageCard.replaceChildren(el('h2', {}, S.stages), el('div', { class: 'error' }, err.message)));
    if (fresh) renderAccount(uid).catch(fail);
  });

  // ---- server settings ----
  let settings = null;
  async function loadSettings() {
    settings = (await api('GET', '/settings')).settings;
    $('#stVerbose').value = settings.verboseLevel;
    $('#stSkipGuides').checked = settings.skipCommonGuides;
    $('#stClientLogs').checked = settings.saveClientLogs;
    $('#settingsNote').textContent = '';
    $('#settingsFiles').textContent = S.settingsFiles(settings.files);
  }
  D.loaders.settings = loadSettings;
  $('#settingsForm').addEventListener('submit', e => {
    e.preventDefault();
    const body = {};
    if ($('#stVerbose').value !== settings.verboseLevel) body.VerboseLevel = $('#stVerbose').value;
    if ($('#stSkipGuides').checked !== settings.skipCommonGuides) body.SkipCommonGuides = $('#stSkipGuides').checked;
    if ($('#stClientLogs').checked !== settings.saveClientLogs) body.SaveClientLogs = $('#stClientLogs').checked;
    if (!Object.keys(body).length) { $('#settingsNote').textContent = S.errors.missing; return; }
    busy(e.submitter || $('#settingsForm button'), async () => {
      try {
        await api('POST', '/settings', body);
        await loadSettings();
        $('#settingsNote').textContent = S.settingsSaved;
      } catch (err) { $('#settingsNote').textContent = err.message; }
    });
  });
})();
