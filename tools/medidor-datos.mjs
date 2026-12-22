// Build tool, not part of the app: makes the names table of the damage meter (src/Medidor.dat): skills, imagines, bosses/elites and gear.
// Skill and monster names come from ZDPS (MIT, https://github.com/Blue-Protocol-Source/BPSR-ZDPS), the boss/elite kind
// from resonance-logs-cn (AGPL-3.0, https://github.com/fudiyangjin/resonance-logs-cn), icons from this repository's iconos/ folder.
// Usage: node tools/medidor-datos.mjs <ZDPS Data folder> <MonsterIdType.json>
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';

const [data, kinds] = process.argv.slice(2);
if (!data || !kinds) { console.error('usage: node tools/medidor-datos.mjs <ZDPS Data folder> <MonsterIdType.json>'); process.exit(1); }
const read = f => JSON.parse(fs.readFileSync(path.join(data, f), 'utf8'));
const clean = s => String(s ?? '').replace(/[\t\r\n]+/g, ' ').trim();
const latin = s => s && !/[\u3000-\u9fff\uac00-\ud7af]/.test(s); // names still in Chinese or Korean are left out
const here = path.dirname(new URL(import.meta.url).pathname.replace(/^\/(\w:)/, '$1'));

// The icons already in the repository, by the name the game gives them (files are "name_hash.png").
const icons = new Map();
const iconRoot = path.join(here, '..', 'iconos');
for (const f of fs.readdirSync(iconRoot, { recursive: true })) {
  const p = String(f).replace(/\\/g, '/'); if (!p.endsWith('.png')) continue;
  const base = path.basename(p, '.png').replace(/_-?\d{8,}$/, ''); // the hash the repository adds, not the game's own number
  if (!icons.has(base)) icons.set(base, p);
}
const icon = s => icons.get(String(s ?? '').split('/').pop()) ?? '';

const out = [];
const skills = read('SkillTable.json'), skillsEn = read('SkillOverrides.en.json');
for (const id of new Set([...Object.keys(skills), ...Object.keys(skillsEn)])) {
  const n = clean(skillsEn[id]?.Name || skills[id]?.Name); if (!latin(n)) continue;
  out.push(['K', id, n, icon(skillsEn[id]?.Icon || skills[id]?.Icon)].join('\t'));
}
// A skill without an icon of its own takes the one of a skill with the same name ("Storm Scythe (Thundercleave)" → "Storm Scythe").
{
  const byName = new Map();
  for (const l of out) { const [, , n, ic] = l.split('\t'); if (ic && !byName.has(n)) byName.set(n, ic); }
  for (let i = 0; i < out.length; i++) {
    const [k, id, n, ic] = out[i].split('\t'); if (k !== 'K' || ic) continue;
    const base = n.replace(/\s*\(.*\)\s*$/, '').replace(/\s*-\s*Stage \d+$/i, '');
    const found = byName.get(n) ?? byName.get(base);
    if (found) out[i] = [k, id, n, found].join('\t');
  }
}
// Imagines (the skills of slots 7 and 8): their cooldown in PvE at tier 1, the shorter ones of higher tiers are worked out in the app.
const fight = read('SkillFightLevelTable.json'), cd = new Map();
for (const r of Object.values(fight)) if (r.PVECoolTime > 0 && !cd.has(r.SkillId)) cd.set(r.SkillId, r.PVECoolTime);
const aoyi = read('SkillAoyiTable.json');
for (const id of Object.keys(skills)) {
  const k = skills[id]; if (!(k.SlotPositionId ?? []).some(x => x === 7 || x === 8) && !aoyi[id]) continue;
  const n = clean(skillsEn[id]?.Name || k.Name); if (!latin(n) || !cd.get(+id)) continue;
  out.push(['I', id, n, icon(skillsEn[id]?.Icon || k.Icon), cd.get(+id)].join('\t'));
}
// Dungeons by scene, with their difficulty, for the history (Z scene name difficulty); other scenes by their own name.
const sceneNames = new Map();
for (const d of Object.values(read('DungeonsTable.json'))) { const n = clean(d.Name); if (latin(n) && d.SceneID && !sceneNames.has(d.SceneID)) sceneNames.set(d.SceneID, [n, clean(d.DungeonTypeName), 1]); }
for (const sc of Object.values(read('SceneTable.json'))) { const n = clean(sc.Name); if (latin(n) && !sceneNames.has(sc.Id)) sceneNames.set(sc.Id, [n, '', 0]); }
for (const [id, [n, diff, dg]] of sceneNames) out.push(['Z', id, n, diff, dg].join('\t'));
const kind = JSON.parse(fs.readFileSync(kinds, 'utf8'));
for (const [id, m] of Object.entries(read('MonsterTable.json'))) {
  const n = clean(m.Name), k = kind[id] ?? 0; if (!latin(n) || k === 0 && !/Dummy/i.test(n)) continue; // only bosses and elites (the rest count as common), and the training dummies by name
  out.push(['M', id, k, n].join('\t'));
}
// Gear: the slot (200 weapon .. 210 charm), its level (GS), quality and name, and its basic and advanced stats with their
// range, worked out like ZDPS does: the attribute libraries of the piece (version 1 plain, 2 by school, first match).
const items = read('ItemTable.json'), fightAttrs = Object.values(read('FightAttrTable.json'));
const libs = [...Object.values(read('EquipAttrLibTable.json')).map(x => ({ ...x, v: 1 })), ...Object.values(read('EquipAttrSchoolLibTable.json')).map(x => ({ ...x, v: 2 }))];
const statName = new Map(fightAttrs.map(f => [f.AttrAdd, [clean(f.OfficialName), f.AttrNumType]]));
const stats = (ids, part) => {
  if (!ids?.length) return '';
  const version = ids[0], list = [];
  for (const lib of ids.slice(1)) {
    const m = libs.find(x => x.v === version && x.AttrLibId === lib && (x.AllowPart ?? []).includes(part)); if (!m) continue;
    (m.AttrEffect ?? []).forEach((ef, i) => {
      if (ef[0] !== 1) return; const s = statName.get(ef[1]); const c = m.AttrEffectConfig?.[i] ?? [0, 0];
      if (s && latin(s[0])) list.push([s[0], c[0], c[1], s[1]].join(':'));
    });
  }
  return list.join(';');
};
// Your own exact gear comes as attribute ids with the roll (0..100) inside their range: the ranges of each id, plain (L) and by school (S).
const effects = lib => (lib.AttrEffect ?? []).map((ef, i) => { if (ef[0] !== 1) return null; const n = statName.get(ef[1]); const c = lib.AttrEffectConfig?.[i] ?? [0, 0]; return n && latin(n[0]) ? [n[0], c[0], c[1], n[1]].join(':') : null; }).filter(Boolean).join(';');
for (const x of Object.values(read('EquipAttrLibTable.json'))) { const e = effects(x); if (e) out.push(['L', x.Id, e].join('\t')); }
for (const x of Object.values(read('EquipAttrSchoolLibTable.json'))) { const e = effects(x); if (e) out.push(['S', x.Id, e].join('\t')); }
// Names of sigils (Type 102) and emblem factors (20010000..20039999), for your own build.
for (const [id, x] of Object.entries(items)) { const n = clean(x.Name); if (latin(n) && (x.Type === 102 || (+id >= 20010000 && +id < 20040000))) out.push(['N', id, n].join('\t')); }
for (const [id, e] of Object.entries(read('EquipTable.json'))) {
  const n = clean(items[id]?.Name); if (!latin(n)) continue;
  out.push(['G', id, e.EquipPart, e.EquipGs, items[id]?.Quality ?? 0, n, stats(e.BasicAttrLibId, e.EquipPart), stats(e.AdvancedAttrLibId, e.EquipPart)].join('\t'));
}
fs.writeFileSync(path.join(here, '..', 'src', 'Medidor.dat'), zlib.gzipSync(out.join('\n'), { level: 9 }));
console.log(out.length, 'rows,', out.filter(l => l[0] === 'K' && !l.endsWith('\t')).length, 'skills with icon');
