'use strict';
// History notes and refusal details in the player's language. The server writes them in English for its log and sends
// their kind and values (see ToolText on the server); a note this file does not know is shown as the server wrote it.
(() => {
  const A = window.App;
  const fmt = n => A.fmt(Number(n));

  // `v` holds the values, `n(key, fallback)` a name from the tables when the server found one.
  const ja = {
    'chars.maxAll': () => '全キャラを最大まで強化', 'chars.max': (v, n) => `${n('character', 'キャラ ' + v.character)} を最大まで強化`,
    'chars.addAll': () => '全キャラを追加', 'equips.addAll': () => '持っていない装備をすべて追加', 'equips.maxAll': () => '全装備を最大まで強化',
    'equips.max': v => `装備 #${v.equip} を最大まで強化`, 'equips.maxSome': v => `装備 ${fmt(v.count)} 個を最大まで強化`,
    'equips.removeSome': v => `装備 ${fmt(v.count)} 個を削除`, 'equips.dismantle': v => `装備 ${fmt(v.count)} 個を分解`,
    'equips.lock': v => `装備 ${fmt(v.count)} 個をロック`, 'equips.unlock': v => `装備 ${fmt(v.count)} 個のロックを解除`,
    'equip.awake': v => `装備 #${v.equip} の覚醒 枠 ${v.slot} を${v.state === 'on' ? 'オン' : 'オフ'}`,
    'items.addAll': () => '全アイテムを上限まで', 'coating.unlock': (v, n) => `${n('item', 'アイテム ' + v.item)} の武器コーデを解放`,
    'fashion.unlock': (v, n) => `コーデ「${n('fashion', v.fashion)}」を解放`,
    'char.add': (v, n) => `${n('character', 'キャラ ' + v.character)} を追加`, 'char.set': (v, n) => `${n('character', 'キャラ ' + v.character)} のレベル・ランク・階級`,
    'equip.add': (v, n) => `${n('equipTemplate', '装備 ' + v.equipTemplate)} を追加`, 'equip.set': v => `装備 #${v.equip} のレベル・突破`,
    'equip.remove': v => `装備 #${v.equip} を削除`, 'item.remove': (v, n) => `${n('item', 'アイテム ' + v.item)} を削除`,
    'item.set': (v, n) => `${n('item', 'アイテム ' + v.item)} を ${fmt(v.count)} 個に`, 'item.add': (v, n) => `${n('item', 'アイテム ' + v.item)} を ${fmt(v.count)} 個入れた`,
    'items.add': v => `アイテム ${fmt(v.count)} 種類を入れた`,
    'skill.level': (v, n) => `${n('character', 'キャラ ' + v.character)} のスキル ${v.skill} を Lv ${v.level} に`,
    'skill.switch': (v, n) => `${n('character', 'キャラ ' + v.character)} の使うスキルを ${v.skill} に`,
    'skill.unlock': (v, n) => `${n('character', 'キャラ ' + v.character)} のスキルを解放`, 'skill.max': (v, n) => `${n('character', 'キャラ ' + v.character)} の全スキルを最大`,
    'awaken.level': (v, n) => `${n('character', 'キャラ ' + v.character)} の覚醒を Lv ${v.level} に`,
    'awaken.switch': (v, n) => `${n('character', 'キャラ ' + v.character)} の覚醒スキルを ${v.skill} に`, 'awaken.max': (v, n) => `${n('character', 'キャラ ' + v.character)} の覚醒を最大`,
    'char.weaponFashion': (v, n) => `${n('character', 'キャラ ' + v.character)} の武器コーデを変更`, 'char.wear': (v, n) => `${n('character', 'キャラ ' + v.character)} に装備 #${v.equip} を付けた`,
    'char.outfit': (v, n) => `${n('character', 'キャラ ' + v.character)} のコーデを「${n('fashion', v.fashion)}」に`,
    'equip.off': v => `装備 #${v.equip} を外した`, 'equip.progress': v => `装備 #${v.equip} のレベル・突破`,
    'equip.resonance': v => `装備 #${v.equip} の共鳴 枠 ${v.slot}`, 'equip.overrun': v => `装備 #${v.equip} の超越を ${v.level} に`,
    'equip.suit': v => `装備 #${v.equip} の超越で選ぶ意識セット`, 'equip.suitRemove': v => `装備 #${v.equip} の超越から意識セットを外した`,
    'cub.add': () => 'CUB を追加', 'cub.set': v => `CUB #${v.partner} のレベル・オーバークロック・品質`, 'cub.skill': v => `CUB #${v.partner} のスキル ${v.skill} を Lv ${v.level} に`,
    'cub.max': v => `CUB #${v.partner} を最大`, 'cub.carry': (v, n) => v.character === '0' ? `CUB #${v.partner} をキャラから外した` : `CUB #${v.partner} を ${n('character', 'キャラ ' + v.character)} に付けた`,
    'cub.main': v => `CUB #${v.partner} のメインスキルを変更`, 'cub.passive': v => `CUB #${v.partner} の付けるサポートスキル`,
    'cub.lock': v => `CUB #${v.partner} を${v.state === 'locked' ? 'ロック' : 'ロック解除'}`,
    'mail.send': v => `メール「${v.title}」を送った`, 'mail.delete': v => `メール「${v.title}」を削除`,
    unlock: v => (v.target === 'all' ? `${kindJa(v.kind)}をすべて解放` : `${kindJa(v.kind)} ${v.target} を解放`) + (v.count ? `（×${v.count}）` : ''),
    'cosmetic.remove': v => `${kindJa(v.kind)} ${v.id} を取り除いた`, look: v => `プロフィールの表示（${parts(v.parts, LOOK_JA)}）`,
    pity: v => `研究の天井（グループ ${v.group}）`, 'signin.again': () => '今日のサインインをやり直せるように',
    'pass.level': v => `バトルパスを Lv ${v.level} に`, 'pass.open': v => `バトルパスの段 ${v.tier} を開いた`, 'pass.again': v => `バトルパスの段 ${v.tier} の報酬をもう一度受け取れるように`,
    'stage.set': v => `${v.stage}：クリア（星 ${v.stars}）`, 'stage.remove': v => `${v.stage}：記録を削除`,
    'stage.chapter': v => `章 ${v.chapter}（難易度 ${v.difficulty}）を全クリア`, 'stage.all': () => '通常ステージを全クリア',
    profile: v => `プロフィール（${parts(v.parts, PROFILE_JA)}）`,
    'account.delete': v => `アカウント ${v.name}（UID ${v.uid}）を削除。バックアップ ${v.backup}`,
    tree: v => `すべてのデータ：${v.collection} を編集`,

    'err.gameRefused': v => `ゲームの処理で断られました（コード ${v.code}）。`, 'err.noCharacter': (v, n) => `${n('character', 'キャラ ' + v.character)} を持っていません。`,
    'err.noEquip': v => `装備 #${v.equip} を持っていません。`, 'err.noItem': (v, n) => `${n('item', 'アイテム ' + v.item)} を持っていません。`,
    'err.noCub': v => `CUB #${v.partner} を持っていません。`,
    'err.skillCap': v => `スキル ${v.skill} は今 Lv ${v.level} ですが、この変更のあとはゲームの上限が Lv ${v.cap} になります。先にスキルのレベルを下げてください。`,
    'err.equipLevel': v => `この突破段階 ${v.breakthrough} ではレベルは 1〜${v.max} です。`, 'err.equipBreakthrough': v => `突破は 0〜${v.max} です。`,
    'err.overrunRange': v => `この武器の超越は 0〜${v.max} です（キャラ専用の段階は、そのキャラが装備しているときに選べます）。`,
    'err.overrunFirst': () => '先に超越レベルを上げてください。', 'err.notWeapon': () => '武器ではありません。',
    'err.notInPool': v => `その共鳴は枠 ${v.slot} に入れられません。`, 'err.needWearer': () => 'この共鳴はキャラが着ているときに選べます。',
    'err.awakeNotMax': () => '覚醒するには、意識を最大の突破・レベルにしてください。', 'err.awakeNoResonance': v => `共鳴 枠 ${v.slot} が空です。先に共鳴を入れてください。`,
    'err.awakeNotAwakeable': () => 'この意識は覚醒できません。', 'err.locked': () => 'ロックされています。先にロックを解除してください。',
    'err.inTeam': () => '保存したチームか意識セットに入っています。ゲーム内で外してください。',
    'err.suitChosen': () => '選んでいるセットは外せません。先に別のセットを選んでください。',
    'err.worn': (v, n) => `${n('character', 'キャラ ' + v.character)} が着ています。先に外してください。`,
    'err.cubPassiveSlots': v => `この品質では、サポートスキルは ${v.max} 個までです。`, 'err.cubMainSkill': () => 'まだ解放されていないメインスキルです。',
    'err.cubSkillUnknown': () => 'この CUB にはそのスキルがありません。',
  };
  const en = {
    'chars.maxAll': () => 'Maxed every character', 'chars.max': (v, n) => `Maxed ${n('character', 'character ' + v.character)}`,
    'chars.addAll': () => 'Added every character', 'equips.addAll': () => 'Added every missing piece of equipment', 'equips.maxAll': () => 'Maxed all equipment',
    'equips.max': v => `Maxed equipment #${v.equip}`, 'equips.maxSome': v => `Maxed ${fmt(v.count)} pieces of equipment`,
    'equips.removeSome': v => `Removed ${fmt(v.count)} pieces of equipment`, 'equips.dismantle': v => `Dismantled ${fmt(v.count)} pieces of equipment`,
    'equips.lock': v => `Locked ${fmt(v.count)} pieces of equipment`, 'equips.unlock': v => `Unlocked ${fmt(v.count)} pieces of equipment`,
    'equip.awake': v => `Hypertune slot ${v.slot} of #${v.equip} ${v.state}`,
    'items.addAll': () => 'Filled every item to its limit', 'coating.unlock': (v, n) => `Unlocked the coating of ${n('item', 'item ' + v.item)}`,
    'fashion.unlock': (v, n) => `Unlocked outfit "${n('fashion', v.fashion)}"`,
    'char.add': (v, n) => `Added ${n('character', 'character ' + v.character)}`, 'char.set': (v, n) => `Level, rank and grade of ${n('character', 'character ' + v.character)}`,
    'equip.add': (v, n) => `Added ${n('equipTemplate', 'equipment ' + v.equipTemplate)}`, 'equip.set': v => `Level and breakthrough of #${v.equip}`,
    'equip.remove': v => `Removed equipment #${v.equip}`, 'item.remove': (v, n) => `Removed ${n('item', 'item ' + v.item)}`,
    'item.set': (v, n) => `${n('item', 'Item ' + v.item)} set to ${fmt(v.count)}`, 'item.add': (v, n) => `Added ${fmt(v.count)} × ${n('item', 'item ' + v.item)}`,
    'items.add': v => `Added ${fmt(v.count)} kinds of items`,
    'skill.level': (v, n) => `Skill ${v.skill} of ${n('character', 'character ' + v.character)} to Lv ${v.level}`,
    'skill.switch': (v, n) => `${n('character', 'Character ' + v.character)} uses skill ${v.skill}`,
    'skill.unlock': (v, n) => `Unlocked skills of ${n('character', 'character ' + v.character)}`, 'skill.max': (v, n) => `Maxed skills of ${n('character', 'character ' + v.character)}`,
    'awaken.level': (v, n) => `Awakening of ${n('character', 'character ' + v.character)} to Lv ${v.level}`,
    'awaken.switch': (v, n) => `${n('character', 'Character ' + v.character)} uses awakening skill ${v.skill}`, 'awaken.max': (v, n) => `Maxed awakening of ${n('character', 'character ' + v.character)}`,
    'char.weaponFashion': (v, n) => `Weapon coating of ${n('character', 'character ' + v.character)}`, 'char.wear': (v, n) => `${n('character', 'Character ' + v.character)} wears #${v.equip}`,
    'char.outfit': (v, n) => `${n('character', 'Character ' + v.character)} wears "${n('fashion', v.fashion)}"`,
    'equip.off': v => `Took off #${v.equip}`, 'equip.progress': v => `Level and breakthrough of #${v.equip}`,
    'equip.resonance': v => `Resonance slot ${v.slot} of #${v.equip}`, 'equip.overrun': v => `Overrun of #${v.equip} to ${v.level}`,
    'equip.suit': v => `Overrun memory set of #${v.equip}`, 'equip.suitRemove': v => `Removed an overrun memory set from #${v.equip}`,
    'cub.add': () => 'Added a CUB', 'cub.set': v => `Level, overclock and quality of CUB #${v.partner}`, 'cub.skill': v => `Skill ${v.skill} of CUB #${v.partner} to Lv ${v.level}`,
    'cub.max': v => `Maxed CUB #${v.partner}`, 'cub.carry': (v, n) => v.character === '0' ? `CUB #${v.partner} brought back` : `CUB #${v.partner} goes with ${n('character', 'character ' + v.character)}`,
    'cub.main': v => `Main skill of CUB #${v.partner}`, 'cub.passive': v => `Support skills worn by CUB #${v.partner}`,
    'cub.lock': v => `CUB #${v.partner} ${v.state}`,
    'mail.send': v => `Sent mail "${v.title}"`, 'mail.delete': v => `Deleted mail "${v.title}"`,
    unlock: v => `Unlocked ${v.target === 'all' ? 'every ' + v.kind : v.kind + ' ' + v.target}${v.count ? ` ×${v.count}` : ''}`,
    'cosmetic.remove': v => `Removed ${v.kind} ${v.id}`, look: v => `Profile display (${v.parts})`,
    pity: v => `Research pity (group ${v.group})`, 'signin.again': () => 'Today\'s sign-in can be claimed again',
    'pass.level': v => `Battle pass to Lv ${v.level}`, 'pass.open': v => `Opened battle pass tier ${v.tier}`, 'pass.again': v => `Battle pass tier ${v.tier} rewards claimable again`,
    'stage.set': v => `${v.stage}: cleared (${v.stars} stars)`, 'stage.remove': v => `${v.stage}: record removed`,
    'stage.chapter': v => `Cleared chapter ${v.chapter} (difficulty ${v.difficulty})`, 'stage.all': () => 'Cleared every ordinary stage',
    profile: v => `Profile (${v.parts})`, 'account.delete': v => `Deleted account ${v.name} (UID ${v.uid}); backup ${v.backup}`,
    tree: v => `All data: edited ${v.collection}`,

    'err.gameRefused': v => `The game refused it (code ${v.code}).`, 'err.noCharacter': (v, n) => `${n('character', 'Character ' + v.character)} is not owned.`,
    'err.noEquip': v => `Equipment #${v.equip} is not owned.`, 'err.noItem': (v, n) => `${n('item', 'Item ' + v.item)} is not owned.`,
    'err.noCub': v => `CUB #${v.partner} is not owned.`,
    'err.skillCap': v => `Skill ${v.skill} is Lv ${v.level}, but after this change the game allows Lv ${v.cap}. Lower the skill first.`,
    'err.equipLevel': v => `At breakthrough ${v.breakthrough} the level is 1-${v.max}.`, 'err.equipBreakthrough': v => `Breakthrough is 0-${v.max}.`,
    'err.overrunRange': v => `This weapon's overrun is 0-${v.max} (character-only steps need that character to wear it).`,
    'err.overrunFirst': () => 'Raise the overrun level first.', 'err.notWeapon': () => 'Not a weapon.',
    'err.notInPool': v => `That resonance cannot go in slot ${v.slot}.`, 'err.needWearer': () => 'This resonance needs a character wearing it.',
    'err.awakeNotMax': () => 'Hypertuning needs the memory at its highest breakthrough and level.', 'err.awakeNoResonance': v => `Resonance slot ${v.slot} is empty; add a resonance first.`,
    'err.awakeNotAwakeable': () => 'This memory cannot be hypertuned.', 'err.locked': () => 'It is locked; unlock it first.',
    'err.inTeam': () => 'It is in a saved team or chip group; take it out in the game.',
    'err.suitChosen': () => 'The chosen set cannot be removed; choose another first.',
    'err.worn': (v, n) => `${n('character', 'Character ' + v.character)} wears it; take it off first.`,
    'err.cubPassiveSlots': v => `At this quality the CUB wears at most ${v.max} support skills.`, 'err.cubMainSkill': () => 'That main skill is not unlocked.',
    'err.cubSkillUnknown': () => 'This CUB has no such skill.',
  };
  const KINDS_JA = { medal: 'メダル', nameplate: 'ネームプレート', emoji: 'スタンプ', title: '称号', chatboard: 'チャットボード', 'chat board': 'チャットボード',
    portrait: 'アイコン', frame: 'フレーム', furniture: '家具', fashion: 'コーデ' };
  const kindJa = k => KINDS_JA[k] || k;
  const PROFILE_JA = { name: '名前', sign: 'ひとこと', level: 'レベル', 'honor level': '栄誉レベル' };
  const LOOK_JA = { portrait: 'アイコン', frame: 'フレーム', medal: 'メダル', 'chat board': 'チャットボード', 'support character': '支援キャラ',
    birthday: '誕生日', gender: '性別', scene: '背景', 'interface coating': 'UI コーデ' };
  // "name, level 5" → "名前, レベル 5"
  function parts(text, words) {
    return String(text || '').split(', ').map(p => {
      const m = /^(.*?)(?: (\d+))?$/.exec(p);
      const w = words[m[1]];
      return w ? (m[2] ? `${w} ${m[2]}` : w) : p;
    }).join('、');
  }

  const table = A.T.lang === 'ja' ? ja : en;
  function say(detail) {
    if (!detail || !table[detail.kind]) return null;
    const names = detail.names || {};
    const n = (key, fallback) => names[key] || fallback;
    try { return table[detail.kind](detail.args || {}, n); } catch { return null; }
  }

  /** A history entry as one line: the note in the page's language, or as the server wrote it. */
  A.noteText = h => {
    const text = say(h.text) || h.note || `${h.collection} ${h.docId}`;
    return h.action === 'undo' ? (A.T.lang === 'ja' ? '取り消し: ' : 'Undo: ') + text : text;
  };
  /** A refusal's detail in the page's language, or null. */
  A.describeError = detail => say(detail);
})();
