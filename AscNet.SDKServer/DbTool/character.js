'use strict';
// One character, in depth: skills and awakening, what liberation opens, the gear worn in each slot (level, resonance,
// overrun), outfits and the CUB that goes with them; and the player's CUBs. Phone only: lists, bottom sheets, one bar.
(() => {
  const A = window.App;
  const { t, el, icon, api, row, list, section, empty, skeleton, fmt, sheet, confirm, toast, fail, busy } = A;

  // ---- strings (kept here so this screen stays in one file) ----
  const STRINGS = {
    ja: {
      ch: {
        open: 'くわしく編集', search: '名前か ID で探す', rarity: n => `★${n}`, gearMetaShort: (l, b) => `Lv ${l} · 突破 ${b}`, basics: 'レベル・ランク・階級', basicsMeta: (l, q, g) => `Lv ${l} · ランク ${q} · 階級 ${g}`,
        skills: 'スキル', skillTab: n => `スキル枠 ${n}`, skillName: (tab, n) => `枠 ${tab} の ${n} 番目`, skillId: id => `スキル ID ${id}`,
        options: n => `${n} 種類から選べます`, locked: '未解放', canUnlock: '解放できます', liberationOpens: n => `解放段階 ${n} で開きます`,
        lockedText: 'ランク・解放段階などの条件を満たすと開きます。', unlockableText: '条件を満たしています。「解放できるスキルを解放」で開きます。',
        levelOf: (l, c) => `Lv ${l} / ${c}`, useSkill: '使うスキル', capNote: (cap, max, bonus) => bonus > 0
          ? `ゲームの上限は Lv ${max}。装備の共鳴・超越などで +${bonus} されるため、ここでは Lv ${cap} までです。`
          : `ゲームの上限は Lv ${cap} です。`,
        capZero: '装備の共鳴・超越だけでゲームの上限に届いているため、レベルを上げられません。',
        maxSkills: '全スキルを最大', maxSkillsMeta: '解放できるものも開いて、装備込みの上限まで上げます', unlockSkills: '解放できるスキルを解放',
        unlockSkillsMeta: 'ランク・解放段階・レベルの条件を満たすスキル枠を開きます', noNames: 'サーバーの表にスキル名がないため、スキルは枠の場所と ID で表示します。',
        awaken: '覚醒', awakenName: n => `覚醒スキル ${n}`, maxAwaken: '覚醒を最大', maxAwakenMeta: '開けられる覚醒スキルをすべて上限まで上げます',
        noAwaken: 'このキャラには覚醒スキルがありません。',
        liberation: '解放段階', liberationStep: n => `段階 ${n}`, reached: '到達', notReached: '未到達', opens: list => `スキル枠を開く: ${list}`,
        opensNothing: 'ステータスと見た目が上がります', liberationNote: '解放段階は「最大まで強化」で上げられます。',
        gear: '装備', weapon: '武器', memory: n => `意識 ${n}`, emptySlot: '空き', gearMeta: (l, m, b) => `Lv ${l}/${m} · 突破 ${b}`,
        resonanceShort: (n, m) => `共鳴 ${n}/${m}`, overrunShort: n => `超越 ${n}`,
        looks: '見た目', outfit: 'コーデ', weaponOutfit: '武器コーデ', defaultLook: '標準の見た目', noOutfits: 'このキャラのコーデは解放されていません。',
        noWeaponOutfits: 'この武器種の武器コーデは解放されていません。', outfitHint: 'コーデの解放は「見た目・コレクション」から行えます。', wearing: '着用中',
        cub: 'CUB', noCub: '連れていません', cubList: 'CUB の一覧', cubListMeta: 'レベル・品質・スキルを変える、追加する',
        chooseCub: '連れていく CUB', takeBack: '連れていかない', withChar: n => `${n} と一緒`,
        // gear slot screen
        change: '付け替える', emptySlotText: '「付け替える」から、持っている装備を付けられます。', takeOff: '外す', takeOffWeapon: '武器は外せません。別の武器に付け替えてください。', chooseGear: n => `${n} に付ける`,
        noCandidates: '付けられる装備を持っていません。', wornByOther: n => `${n} が着用中（入れ替えます）`, swapNote: '武器を別のキャラから移すと、そのキャラには今の武器が渡ります。',
        progress: 'レベル・突破', breakthrough: '突破', level: 'レベル', resonance: '共鳴', slot: n => `枠 ${n}`, emptyRes: '空き',
        resonanceKinds: { attrib: '能力値', skill: 'スキル', weaponskill: '武器スキル', other: 'そのほか' },
        chooseResonance: n => `共鳴 枠 ${n}`, clearResonance: 'この枠を空にする', noChoices: 'この枠に入れられるものがありません。',
        resonanceNeedsWearer: '意識のスキル共鳴と武器スキル共鳴は、キャラが着ているときに選べます。',
        overrun: '超越（ハーモニー）', overrunLevel: '超越レベル', suit: '選ぶ意識セット', noSuit: 'まだ選んでいません',
        chooseSuit: '意識セットを選ぶ', overrunFirst: '先に超越レベルを上げてください。', maxGear: 'この装備を最大まで強化',
        // CUBs
        cubs: 'CUB', ownedCubs: n => `所持 ${n} 体`, noCubsTitle: 'CUB を持っていません', noCubsText: '下のボタンから追加できます。',
        addCub: 'CUB を追加', searchCubs: 'CUB を名前か ID で探す', cubMeta: (l, m, b, q) => `Lv ${l}/${m} · オーバークロック ${b} · 品質 ${q}`,
        overclock: 'オーバークロック', quality: '品質', mainSkill: 'メインスキル', passiveSkill: 'サポートスキル', maxCub: 'この CUB を最大',
        carrier: n => n ? `${n} と一緒` : 'だれにも付いていません', sendWith: 'キャラに付ける',
      },
      errors: { 'bad-partner': 'その CUB はありません。' },
    },
    en: {
      ch: {
        open: 'Edit in depth', search: 'Find by name or ID', rarity: n => `${n}★`, gearMetaShort: (l, b) => `Lv ${l} · Breakthrough ${b}`, basics: 'Level, rank and grade', basicsMeta: (l, q, g) => `Lv ${l} · Rank ${q} · Grade ${g}`,
        skills: 'Skills', skillTab: n => `Skill tab ${n}`, skillName: (tab, n) => `Tab ${tab}, skill ${n}`, skillId: id => `Skill ID ${id}`,
        options: n => `${n} to choose from`, locked: 'Locked', canUnlock: 'Can unlock', liberationOpens: n => `Opens at liberation ${n}`,
        lockedText: 'Opens when the rank, liberation or level condition is met.', unlockableText: 'The condition is met. Use "Unlock available skills" to open it.',
        levelOf: (l, c) => `Lv ${l} / ${c}`, useSkill: 'Skill in use', capNote: (cap, max, bonus) => bonus > 0
          ? `The game's cap is Lv ${max}. Resonance, overrun and similar add +${bonus}, so this goes up to Lv ${cap}.`
          : `The game's cap is Lv ${cap}.`,
        capZero: 'Gear bonuses alone already reach the game\'s cap, so the level cannot go up.',
        maxSkills: 'Max all skills', maxSkillsMeta: 'Opens what can be opened and raises every skill to its cap with the current gear',
        unlockSkills: 'Unlock available skills', unlockSkillsMeta: 'Opens skill slots whose rank, liberation or level condition is met',
        noNames: 'The server\'s tables have no skill names, so skills are shown by their place and ID.',
        awaken: 'Awakening', awakenName: n => `Awakening skill ${n}`, maxAwaken: 'Max awakening', maxAwakenMeta: 'Raises every awakening skill that can open to its cap',
        noAwaken: 'This character has no awakening skills.',
        liberation: 'Liberation', liberationStep: n => `Step ${n}`, reached: 'Reached', notReached: 'Not yet', opens: list => `Opens skill slots: ${list}`,
        opensNothing: 'Raises stats and the look', liberationNote: 'Liberation goes up with "Max out".',
        gear: 'Gear', weapon: 'Weapon', memory: n => `Memory ${n}`, emptySlot: 'Empty', gearMeta: (l, m, b) => `Lv ${l}/${m} · Breakthrough ${b}`,
        resonanceShort: (n, m) => `Resonance ${n}/${m}`, overrunShort: n => `Overrun ${n}`,
        looks: 'Looks', outfit: 'Outfit', weaponOutfit: 'Weapon coating', defaultLook: 'Default look', noOutfits: 'No outfit of this character is unlocked.',
        noWeaponOutfits: 'No coating for this weapon type is unlocked.', outfitHint: 'Unlock outfits under "Looks and collection".', wearing: 'Worn',
        cub: 'CUB', noCub: 'None', cubList: 'CUBs', cubListMeta: 'Change level, quality and skills, add new ones',
        chooseCub: 'CUB to bring', takeBack: 'Bring none', withChar: n => `With ${n}`,
        change: 'Change', emptySlotText: 'Use "Change" to put on equipment you own.', takeOff: 'Take off', takeOffWeapon: 'A weapon cannot be taken off; change it to another weapon.', chooseGear: n => `Put on: ${n}`,
        noCandidates: 'No equipment the character can wear here.', wornByOther: n => `Worn by ${n} (they swap)`, swapNote: 'Moving a weapon from another character gives them the current one.',
        progress: 'Level and breakthrough', breakthrough: 'Breakthrough', level: 'Level', resonance: 'Resonance', slot: n => `Slot ${n}`, emptyRes: 'Empty',
        resonanceKinds: { attrib: 'Stats', skill: 'Skill', weaponskill: 'Weapon skill', other: 'Other' },
        chooseResonance: n => `Resonance slot ${n}`, clearResonance: 'Empty this slot', noChoices: 'Nothing can go in this slot.',
        resonanceNeedsWearer: 'Skill resonance and weapon-skill resonance can be chosen while a character wears it.',
        overrun: 'Overrun (Harmony)', overrunLevel: 'Overrun level', suit: 'Chosen memory set', noSuit: 'None chosen',
        chooseSuit: 'Choose a memory set', overrunFirst: 'Raise the overrun level first.', maxGear: 'Max out this equipment',
        cubs: 'CUBs', ownedCubs: n => `${n} owned`, noCubsTitle: 'No CUBs', noCubsText: 'Add one with the button below.',
        addCub: 'Add a CUB', searchCubs: 'Find a CUB by name or ID', cubMeta: (l, m, b, q) => `Lv ${l}/${m} · Overclock ${b} · Quality ${q}`,
        overclock: 'Overclock', quality: 'Quality', mainSkill: 'Main skill', passiveSkill: 'Support skill', maxCub: 'Max out this CUB',
        carrier: n => n ? `With ${n}` : 'Not with anyone', sendWith: 'Bring with a character',
      },
      errors: { 'bad-partner': 'There is no such CUB.' },
    },
  };
  const own = STRINGS[A.T.lang] || STRINGS.en;
  A.T.ch = own.ch;
  Object.assign(A.T.errors, own.errors);
  const c = (key, ...args) => t('ch.' + key, ...args);

  // ---- data ----
  async function detail(uid, cid) {
    return (await api('GET', '/character?' + new URLSearchParams({ uid, id: cid }))).character;
  }
  /** Posts a change, then redraws the current screen (which reloads its own data). */
  async function change(uid, path, body, button, message) {
    return busy(button, async () => {
      try {
        const data = await api('POST', path, Object.assign({ uid: Number(uid) }, body));
        A.forgetPlayer(uid);
        toast(typeof message === 'function' ? message(data.result) : message || t('saved'));
        A.render();
        return data.result === undefined ? true : data.result;
      } catch (e) {
        fail(e);
        return undefined;
      }
    });
  }
  /** A resonance as a player reads it: stats by their effect, skills by kind and ID (the server's tables have no skill names). */
  const resonanceTitle = r => {
    const kind = c('resonanceKinds')[r.kind] || r.kind;
    return r.kind === 'attrib' ? `${kind} · ${r.label}` : `${kind} ${r.id}`;
  };
  const levelTag = (level, cap) => el('span', { class: 'value' }, c('levelOf', level, cap));

  // ---- the character screen ----
  A.route('/p/:uid/c/:cid', async ({ uid, cid }, seq) => {
    A.screen(seq, { title: t('loading'), back: `/p/${uid}/chars`, body: skeleton(8) });
    const [d, p] = await Promise.all([detail(uid, cid), A.player(uid)]);
    const basic = p.characters.find(x => String(x.id) === String(cid));
    const hasAwaken = d.awaken.length > 0;

    const tabs = [...new Set(d.skills.map(s => s.tab))];
    const skillSections = tabs.map(tab => section(c('skillTab', tab), list(d.skills.filter(s => s.tab === tab).map(s => row({
      title: c('skillName', tab, s.order),
      meta: [s.skillId ? c('skillId', s.skillId) : c('skillId', s.options[0] && s.options[0].id), s.options.length > 1 ? c('options', s.options.length) : null,
        !s.unlocked && s.liberationStep ? c('liberationOpens', s.liberationStep) : null].filter(Boolean).join(' · '),
      end: s.unlocked ? levelTag(s.level, Math.max(s.cap, 0)) : el('span', { class: 'tag' + (s.canUnlock ? ' brand' : '') }, s.canUnlock ? c('canUnlock') : c('locked')),
      chevron: true, onclick: () => skillSheet(uid, cid, s),
    })))));

    const awakenSection = hasAwaken ? section(c('awaken'), list(d.awaken.map(g => row({
      title: c('awakenName', g.order), meta: [c('skillId', g.skillId || g.options[0].id), g.options.length > 1 ? c('options', g.options.length) : null].filter(Boolean).join(' · '),
      end: g.unlocked ? levelTag(g.level, g.max) : el('span', { class: 'tag' + (g.canUnlock ? ' brand' : '') }, g.canUnlock ? c('canUnlock') : c('locked')),
      chevron: true, onclick: () => awakenSheet(uid, cid, g),
    })))) : null;

    const groupPlace = id => { const s = d.skills.find(x => x.groupId === id); return s ? c('skillName', s.tab, s.order) : `#${id}`; };
    const liberationSection = d.liberation.length ? section(c('liberation'), list(d.liberation.map(step => row({
      title: c('liberationStep', step.level), meta: step.skillGroups.length ? c('opens', step.skillGroups.map(groupPlace).join(t('listSep'))) : c('opensNothing'),
      end: el('span', { class: 'tag' + (step.reached ? ' good' : '') }, step.reached ? c('reached') : c('notReached')),
    }))), el('p', { class: 'note' }, c('liberationNote'))) : null;

    const gearSection = section(c('gear'), list(d.gear.map(slot => {
      const x = slot.equip;
      const name = slot.site === 0 ? c('weapon') : c('memory', slot.site);
      return row({
        lead: slot.site === 0 ? 'sword' : 'box', title: x ? x.name : c('emptySlot'),
        meta: x ? [name, c('gearMeta', x.level, x.maxLevel, x.breakthrough), x.resonanceSlots ? c('resonanceShort', x.resonances.length, x.resonanceSlots) : null,
          x.overrun && x.overrun.level ? c('overrunShort', x.overrun.level) : null].filter(Boolean).join(' · ') : name,
        cls: x ? '' : 'dim', chevron: true, onclick: () => A.go(`/p/${uid}/c/${cid}/s/${slot.site}`),
      });
    })));

    const outfitName = (d.fashions.find(f => f.id === d.fashionId) || {}).name;
    const weaponOutfitName = (d.weaponFashions.find(f => f.id === d.weaponFashionId) || {}).name;
    const looksSection = section(c('looks'), list([
      row({ lead: 'sparkle', title: c('outfit'), meta: outfitName || c('defaultLook'), chevron: true, onclick: () => outfitSheet(uid, cid, d) }),
      row({ lead: 'sword', title: c('weaponOutfit'), meta: weaponOutfitName || c('defaultLook'), chevron: true, onclick: () => weaponOutfitSheet(uid, cid, d) }),
    ]));

    const cubSection = section(c('cub'), list([
      row({ lead: 'cub', title: d.partner ? d.partner.name : c('noCub'), meta: d.partner ? c('cubMeta', d.partner.level, d.partner.levelLimit, d.partner.breakthrough, d.partner.quality) : null,
        cls: d.partner ? '' : 'dim', chevron: true, onclick: () => carrySheet(uid, cid, d) }),
      row({ lead: 'list', title: c('cubList'), meta: c('cubListMeta'), chevron: true, onclick: () => A.go(`/p/${uid}/cubs`) }),
    ]));

    A.screen(seq, {
      title: d.name, subtitle: d.detail || `ID ${d.id}`, back: `/p/${uid}/chars`,
      menu: [
        { icon: 'bolt', label: c('maxSkills'), meta: c('maxSkillsMeta'), run: () => change(uid, '/character/skill/max', { id: d.id }, null, A.outcome) },
        { icon: 'plus', label: c('unlockSkills'), meta: c('unlockSkillsMeta'), run: () => change(uid, '/character/skill/unlock', { id: d.id }, null, A.outcome) },
        hasAwaken ? { icon: 'sparkle', label: c('maxAwaken'), meta: c('maxAwakenMeta'), run: () => change(uid, '/character/awaken/max', { id: d.id }, null, A.outcome) } : null,
      ].filter(Boolean),
      body: [
        el('div', { class: 'hero' },
          el('div', { class: 'facts' },
            el('span', {}, t('level'), ' ', el('b', {}, fmt(d.level))),
            el('span', {}, t('quality'), ' ', el('b', {}, fmt(d.quality))),
            el('span', {}, t('grade'), ' ', el('b', {}, fmt(d.grade))),
            d.liberation.length ? el('span', {}, c('liberation'), ' ', el('b', {}, fmt(d.liberateLv))) : null)),
        section(null, list([row({ lead: 'person', title: c('basics'), meta: c('basicsMeta', d.level, d.quality, d.grade), chevron: true,
          onclick: () => basic && A.charSheet(uid, basic) })])),
        skillSections.length ? skillSections : section(c('skills'), empty(c('skills'), null)),
        skillSections.length ? el('p', { class: 'note' }, c('noNames')) : null,
        awakenSection, liberationSection, gearSection, looksSection, cubSection,
      ],
      bar: el('button', { class: 'btn primary', type: 'button', onclick: e => change(uid, '/player/character/max', { id: d.id }, e.currentTarget, A.outcome) },
        icon('bolt'), t('maxOne')),
    });
  });

  function skillSheet(uid, cid, s) {
    if (!s.unlocked) {
      const unlock = el('button', { class: 'btn primary', type: 'button' }, icon('plus'), c('unlockSkills'));
      const sh = sheet({ title: c('skillName', s.tab, s.order), sub: c('skillId', s.options[0] && s.options[0].id),
        body: el('p', {}, s.canUnlock ? c('unlockableText') : (s.liberationStep ? c('liberationOpens', s.liberationStep) + '。' : '') + c('lockedText')),
        footer: s.canUnlock ? [unlock] : null });
      unlock.addEventListener('click', async () => { if (await change(uid, '/character/skill/unlock', { id: Number(cid) }, unlock, A.outcome) !== undefined) sh.close(); });
      return;
    }
    const cap = Math.max(s.cap, 1);
    const st = A.stepper(s.level, { min: 1, max: cap, label: t('level') });
    const pick = s.options.length > 1 ? A.chips(s.options.map(o => ({ value: o.id, label: String(o.id) })), s.skillId, () => {}, c('useSkill')) : null;
    const save = el('button', { class: 'btn primary', type: 'button' }, t('save'));
    const toMax = el('button', { class: 'btn', type: 'button', disabled: s.level >= cap }, icon('bolt'), t('toLimit'));
    const sh = sheet({
      title: c('skillName', s.tab, s.order), sub: c('skillId', s.skillId),
      body: el('div', { class: 'form' },
        pick ? el('div', { class: 'field' }, el('span', {}, c('useSkill')), pick.node) : null,
        el('label', { class: 'field' }, el('span', {}, t('level')), st.node,
          el('small', {}, s.cap < 1 ? c('capZero') : c('capNote', cap, s.effectMax || cap, s.bonus)))),
      footer: [toMax, save],
    });
    toMax.addEventListener('click', () => st.set(cap));
    save.addEventListener('click', () => busy(save, async () => {
      let ok = true;
      if (pick && pick.get() !== s.skillId) ok = await change(uid, '/character/skill/switch', { id: Number(cid), skillId: pick.get() }) !== undefined;
      const skillId = pick ? pick.get() : s.skillId;
      if (ok && st.read() !== s.level) ok = await change(uid, '/character/skill', { id: Number(cid), skillId, level: st.read() }) !== undefined;
      if (ok) sh.close();
    }));
  }

  function awakenSheet(uid, cid, g) {
    if (!g.unlocked && !g.canUnlock) {
      sheet({ title: c('awakenName', g.order), sub: c('skillId', g.options[0].id), body: el('p', {}, c('lockedText')) });
      return;
    }
    const st = A.stepper(Math.max(g.level, 1), { min: 1, max: Math.max(g.max, 1), label: t('level') });
    const pick = g.unlocked && g.options.length > 1 ? A.chips(g.options.map(o => ({ value: o.id, label: String(o.id) })), g.skillId, () => {}, c('useSkill')) : null;
    const save = el('button', { class: 'btn primary', type: 'button' }, t('save'));
    const toMax = el('button', { class: 'btn', type: 'button' }, icon('bolt'), t('toLimit'));
    const sh = sheet({
      title: c('awakenName', g.order), sub: c('skillId', g.skillId || g.options[0].id),
      body: el('div', { class: 'form' },
        !g.unlocked ? el('p', { class: 'meta' }, c('unlockableText')) : null,
        pick ? el('div', { class: 'field' }, el('span', {}, c('useSkill')), pick.node) : null,
        el('label', { class: 'field' }, el('span', {}, t('level')), st.node, el('small', {}, t('limitIs', g.max)))),
      footer: [toMax, save],
    });
    toMax.addEventListener('click', () => st.set(g.max));
    save.addEventListener('click', () => busy(save, async () => {
      let ok = true;
      if (!g.unlocked || st.read() !== g.level) ok = await change(uid, '/character/awaken', { id: Number(cid), groupId: g.groupId, level: st.read() }) !== undefined;
      if (ok && pick && pick.get() !== g.skillId) ok = await change(uid, '/character/awaken/switch', { id: Number(cid), skillId: pick.get() }) !== undefined;
      if (ok) sh.close();
    }));
  }

  /** A full-screen list of choices; tapping one runs `choose(item)` and closes the list when it succeeds. */
  function choiceSheet({ title, sub, items, current, emptyText, footer, search }) {
    let sh;
    const holder = el('div');
    const field = search ? A.searchField(search, q => draw(q), { autofocus: true }) : null;
    function draw(q = '') {
      const shown = items.filter(x => !q || String(x.id) === q || x.title.toLowerCase().includes(q.toLowerCase()) || (x.meta || '').toLowerCase().includes(q.toLowerCase()));
      holder.fill(shown.length ? list(shown.map(x => row({
        lead: x.lead, title: x.title, meta: x.meta, cls: x.id === current ? 'selected' : '',
        end: x.id === current ? el('span', { class: 'tag brand' }, c('wearing')) : x.end || null,
        onclick: async () => { if (await x.choose() !== undefined) sh.close(); },
      }))) : empty(emptyText || t('noMatch'), null));
    }
    draw();
    sh = sheet({ title, sub, full: true, body: [field ? el('div', { class: 'searchbar' }, field.node) : null, holder], footer });
    return sh;
  }

  function outfitSheet(uid, cid, d) {
    choiceSheet({
      title: c('outfit'), sub: d.name, current: d.fashionId, emptyText: c('noOutfits'),
      footer: [el('p', { class: 'meta' }, c('outfitHint'))],
      items: d.fashions.map(f => ({ id: f.id, title: f.name, meta: `ID ${f.id}`,
        choose: () => change(uid, '/character/fashion', { id: Number(cid), fashionId: f.id }) })),
    });
  }

  function weaponOutfitSheet(uid, cid, d) {
    choiceSheet({
      title: c('weaponOutfit'), sub: d.name, current: d.weaponFashionId, emptyText: c('noWeaponOutfits'),
      items: [{ id: 0, title: c('defaultLook'), choose: () => change(uid, '/character/weaponfashion', { id: Number(cid), weaponFashionId: 0 }) }]
        .concat(d.weaponFashions.map(f => ({ id: f.id, title: f.name, meta: `ID ${f.id}`,
          choose: () => change(uid, '/character/weaponfashion', { id: Number(cid), weaponFashionId: f.id }) }))),
    });
  }

  async function carrySheet(uid, cid, d) {
    const partners = (await api('GET', '/partners?' + new URLSearchParams({ uid })).catch(e => { fail(e); return null; }));
    if (!partners) return;
    const current = d.partner ? d.partner.id : 0;
    choiceSheet({
      title: c('chooseCub'), sub: d.name, current, emptyText: c('noCubsTitle'),
      items: [{ id: 0, title: c('takeBack'), choose: () => current ? change(uid, '/partner/carry', { partnerId: current, id: 0 }) : true }]
        .concat(partners.items.map(x => ({ id: x.id, title: x.name, meta: [c('cubMeta', x.level, x.levelLimit, x.breakthrough, x.quality), x.carrier && x.characterId !== Number(cid) ? c('withChar', x.carrier) : null].filter(Boolean).join(' · '),
          choose: () => change(uid, '/partner/carry', { partnerId: x.id, id: Number(cid) }) }))),
    });
  }

  // ---- one gear slot ----
  A.route('/p/:uid/c/:cid/s/:site', async ({ uid, cid, site }, seq) => {
    const back = `/p/${uid}/c/${cid}`;
    A.screen(seq, { title: t('loading'), back, body: skeleton(6) });
    const d = await detail(uid, cid);
    const n = Number(site);
    const slotName = n === 0 ? c('weapon') : c('memory', n);
    const x = (d.gear.find(g => g.site === n) || {}).equip;
    const changeBtn = el('button', { class: 'btn primary', type: 'button', onclick: () => gearPicker(uid, cid, n, slotName, d.name) }, icon('sword'), c('change'));
    if (!x) {
      A.screen(seq, { title: slotName, subtitle: d.name, back, body: empty(c('emptySlot'), c('emptySlotText')), bar: changeBtn });
      return;
    }
    const resRows = Array.from({ length: x.resonanceSlots }, (_, i) => {
      const r = x.resonances.find(v => v.slot === i + 1);
      return row({ title: c('slot', i + 1), meta: r ? resonanceTitle(r) : c('emptyRes'), cls: r ? '' : 'dim', chevron: true,
        onclick: () => resonanceSheet(uid, x, i + 1, r) });
    });
    let suits = null;
    const suitName = id => (suits && (suits.find(s => s.id === id) || {}).name) || `#${id}`;
    if (x.overrun && x.overrun.choseSuit) suits = (await api('GET', '/equip/suits').catch(() => ({ items: [] }))).items;
    A.screen(seq, {
      title: slotName, subtitle: d.name, back,
      menu: [
        { icon: 'bolt', label: c('maxGear'), run: () => change(uid, '/player/equip/max', { equipId: x.id }, null, A.outcome) },
        n > 0 ? { icon: 'close', label: c('takeOff'), run: async () => { if (await change(uid, '/character/gear/off', { equipId: x.id }) !== undefined) A.back(back); } } : null,
      ].filter(Boolean),
      body: [
        el('div', { class: 'hero' }, el('h2', {}, x.name),
          el('div', { class: 'facts' }, el('span', {}, `ID ${x.templateId} · #${x.id}`), x.quality ? el('span', {}, c('rarity', x.quality)) : null)),
        section(c('progress'), list([
          row({ title: c('level'), end: el('span', { class: 'value' }, `${x.level} / ${x.maxLevel}`), chevron: true, onclick: () => progressSheet(uid, x) }),
          row({ title: c('breakthrough'), end: el('span', { class: 'value' }, `${x.breakthrough} / ${x.maxBreakthrough}`), chevron: true, onclick: () => progressSheet(uid, x) }),
        ])),
        x.resonanceSlots ? section(c('resonance'), list(resRows), x.characterId ? null : el('p', { class: 'note' }, c('resonanceNeedsWearer'))) : null,
        x.overrun && (x.overrun.max > 0 || x.overrun.level > 0) ? section(c('overrun'), list([
          row({ title: c('overrunLevel'), end: el('span', { class: 'value' }, `${x.overrun.level} / ${x.overrun.max}`), chevron: true, onclick: () => overrunSheet(uid, x) }),
          row({ title: c('suit'), meta: x.overrun.choseSuit ? suitName(x.overrun.choseSuit) : c('noSuit'), chevron: true, onclick: () => suitSheet(uid, x) }),
        ])) : null,
        n === 0 ? el('p', { class: 'note' }, c('takeOffWeapon')) : null,
      ],
      bar: changeBtn,
    });
  });

  async function gearPicker(uid, cid, site, slotName, charName) {
    let items;
    try { items = (await api('GET', '/character/gear/candidates?' + new URLSearchParams({ uid, id: cid, site }))).items; } catch (e) { fail(e); return; }
    choiceSheet({
      title: c('chooseGear', slotName), sub: charName, emptyText: c('noCandidates'), search: site === 0 ? null : t('filterEquips'),
      footer: site === 0 ? [el('p', { class: 'meta' }, c('swapNote'))] : null,
      items: items.map(g => ({ id: g.id, title: g.name, meta: [g.quality ? c('rarity', g.quality) : null, c('gearMetaShort', g.level, g.breakthrough), g.wearer ? c('wornByOther', g.wearer) : null].filter(Boolean).join(' · '),
        choose: () => change(uid, '/character/gear', { id: Number(cid), equipId: g.id }) })),
    });
  }

  function progressSheet(uid, x) {
    const steps = x.breakthroughs.length ? x.breakthroughs : [x.breakthrough];
    const bt = A.chips(steps.map(v => ({ value: v, label: String(v) })), x.breakthrough, () => {}, c('breakthrough'));
    const st = A.stepper(x.level, { min: 1, max: x.maxLevel, label: c('level') });
    const save = el('button', { class: 'btn primary', type: 'button' }, t('save'));
    const sh = sheet({ title: c('progress'), sub: x.name, body: el('div', { class: 'form' },
      el('div', { class: 'field' }, el('span', {}, c('breakthrough')), bt.node),
      el('label', { class: 'field' }, el('span', {}, c('level')), st.node, el('small', {}, t('limitIs', x.maxLevel)))), footer: [save] });
    save.addEventListener('click', async () => {
      const body = { equipId: x.id };
      if (bt.get() !== x.breakthrough) body.breakthrough = bt.get();
      if (st.read() !== x.level || body.breakthrough !== undefined) body.level = st.read();
      if (Object.keys(body).length === 1) { sh.close(); return; }
      if (await change(uid, '/equip/progress', body, save) !== undefined) sh.close();
    });
  }

  async function resonanceSheet(uid, x, slot, current) {
    let items;
    try { items = (await api('GET', '/equip/resonance?' + new URLSearchParams({ uid, equipId: x.id, slot }))).items; } catch (e) { fail(e); return; }
    const kinds = c('resonanceKinds');
    const curId = current ? `${current.kind}:${current.id}` : null;
    const clear = current ? el('button', { class: 'btn danger', type: 'button' }, icon('trash'), c('clearResonance')) : null;
    const sh = choiceSheet({
      title: c('chooseResonance', slot), sub: x.name, current: curId, emptyText: c('noChoices'), search: items.length > 12 ? c('search') : null,
      footer: clear ? [clear] : null,
      items: items.map(r => ({ id: `${r.kind}:${r.id}`, title: resonanceTitle(r), meta: r.kind === 'attrib' ? `${kinds.attrib} · ID ${r.id}` : null,
        choose: () => change(uid, '/equip/resonance', { equipId: x.id, slot, kind: r.kind, resonanceId: r.id }) })),
    });
    if (clear) clear.addEventListener('click', async () => { if (await change(uid, '/equip/resonance', { equipId: x.id, slot, kind: 'clear' }, clear) !== undefined) sh.close(); });
  }

  function overrunSheet(uid, x) {
    const st = A.stepper(x.overrun.level, { min: 0, max: x.overrun.max, label: c('overrunLevel') });
    const save = el('button', { class: 'btn primary', type: 'button' }, t('save'));
    const toMax = el('button', { class: 'btn', type: 'button' }, icon('bolt'), t('toLimit'));
    const sh = sheet({ title: c('overrun'), sub: x.name, body: el('div', { class: 'form' },
      el('label', { class: 'field' }, el('span', {}, c('overrunLevel')), st.node, el('small', {}, t('limitIs', x.overrun.max)))), footer: [toMax, save] });
    toMax.addEventListener('click', () => st.set(x.overrun.max));
    save.addEventListener('click', async () => {
      if (st.read() === x.overrun.level) { sh.close(); return; }
      if (await change(uid, '/equip/overrun', { equipId: x.id, level: st.read() }, save) !== undefined) sh.close();
    });
  }

  async function suitSheet(uid, x) {
    if (!x.overrun.level) { toast(c('overrunFirst'), { bad: true }); return; }
    let suits;
    try { suits = (await api('GET', '/equip/suits')).items; } catch (e) { fail(e); return; }
    choiceSheet({
      title: c('chooseSuit'), sub: x.name, current: x.overrun.choseSuit, search: t('filterEquips'),
      items: suits.map(s => ({ id: s.id, title: s.name, meta: `ID ${s.id}`, choose: () => change(uid, '/equip/overrun/suit', { equipId: x.id, suitId: s.id }) })),
    });
  }

  // ---- the player's CUBs ----
  A.route('/p/:uid/cubs', async ({ uid }, seq) => {
    A.screen(seq, { title: c('cubs'), back: `/p/${uid}/chars`, body: skeleton(6) });
    const [r, p] = await Promise.all([api('GET', '/partners?' + new URLSearchParams({ uid })), A.player(uid)]);
    const items = r.items;
    A.screen(seq, {
      title: c('cubs'), subtitle: p.profile.name, back: `/p/${uid}/chars`,
      body: items.length ? [el('h2', { class: 'label' }, c('ownedCubs', fmt(items.length))), list(items.map(x => row({
        lead: 'cub', title: x.name, meta: [c('cubMeta', x.level, x.levelLimit, x.breakthrough, x.quality), c('carrier', x.carrier)].join(' · '),
        end: x.carrier ? el('span', { class: 'tag' }, c('wearing')) : null, chevron: true, onclick: () => cubSheet(uid, x, p),
      })))] : empty(c('noCubsTitle'), c('noCubsText')),
      bar: el('button', { class: 'btn primary', type: 'button', onclick: () => addCub(uid) }, icon('plus'), c('addCub')),
    });
  });

  function cubSheet(uid, x, p) {
    const bt = A.chips(x.breakthroughs.map(v => ({ value: v, label: String(v) })), x.breakthrough, () => {}, c('overclock'));
    const st = A.stepper(x.level, { min: 1, max: 999, label: t('level') });
    const q = A.chips(x.qualities.map(v => ({ value: v, label: String(v) })), x.quality, () => {}, c('quality'));
    const skillSteppers = x.skills.map(s => ({ s, st: A.stepper(s.level, { min: 1, max: Math.max(s.max, 1), label: s.name || `ID ${s.id}` }) }));
    const save = el('button', { class: 'btn primary', type: 'button' }, t('save'));
    const max = el('button', { class: 'btn', type: 'button' }, icon('bolt'), c('maxCub'));
    const send = el('button', { class: 'btn text', type: 'button' }, icon('person'), c('sendWith'));
    const sh = sheet({
      title: x.name, sub: `ID ${x.templateId} · #${x.id}`,
      body: el('div', { class: 'form' },
        el('div', { class: 'field' }, el('span', {}, c('overclock')), bt.node),
        el('label', { class: 'field' }, el('span', {}, t('level')), st.node, el('small', {}, t('limitIs', x.levelLimit))),
        x.qualities.length ? el('div', { class: 'field' }, el('span', {}, c('quality')), q.node) : null,
        skillSteppers.map(({ s, st: ss }) => el('label', { class: 'field' },
          el('span', {}, `${s.type === 1 ? c('mainSkill') : c('passiveSkill')} · ${s.name || 'ID ' + s.id}`), ss.node, el('small', {}, t('limitIs', s.max)))),
        el('div', {}, send)),
      footer: [max, save],
    });
    save.addEventListener('click', () => busy(save, async () => {
      const body = { partnerId: x.id };
      if (q.get() !== x.quality) body.quality = q.get();
      if (bt.get() !== x.breakthrough || st.read() !== x.level) { body.breakthrough = bt.get(); body.level = st.read(); }
      let ok = true;
      if (Object.keys(body).length > 1) ok = await change(uid, '/partner/set', body) !== undefined;
      for (const { s, st: ss } of skillSteppers) {
        if (!ok) break;
        if (ss.read() !== s.level) ok = await change(uid, '/partner/skill', { partnerId: x.id, skillId: s.id, level: ss.read() }) !== undefined;
      }
      if (ok) sh.close();
    }));
    max.addEventListener('click', async () => { if (await change(uid, '/partner/max', { partnerId: x.id }, max, A.outcome) !== undefined) sh.close(); });
    send.addEventListener('click', async () => {
      await sh.close();
      choiceSheet({
        title: c('sendWith'), sub: x.name, current: x.characterId || null,
        search: t('filterOwned'),
        items: [{ id: 0, title: c('takeBack'), choose: () => change(uid, '/partner/carry', { partnerId: x.id, id: 0 }) }]
          .concat(p.characters.map(ch => ({ id: ch.id, title: A.nameOf(ch), meta: `ID ${ch.id}`, choose: () => change(uid, '/partner/carry', { partnerId: x.id, id: ch.id }) }))),
      });
    });
  }

  async function addCub(uid) {
    let items;
    try { items = (await api('GET', '/partners/catalog')).items; } catch (e) { fail(e); return; }
    choiceSheet({
      title: c('addCub'), search: c('searchCubs'),
      items: items.map(x => ({ id: x.id, title: x.name, meta: [x.detail, `ID ${x.id}`].filter(Boolean).join(' · '), lead: 'plus',
        choose: () => change(uid, '/partner', { templateId: x.id }) })),
    });
  }
})();
