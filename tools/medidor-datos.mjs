// Build tool, not part of the app: makes the names table of the damage meter (src/Medidor.dat), skills and bosses/elites.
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
// Imagines (the skills of slots 7 and 8): their cooldown in PvE at tier 1, the shorter ones of higher tiers are worked out in the app.
const fight = read('SkillFightLevelTable.json'), cd = new Map();
for (const r of Object.values(fight)) if (r.PVECoolTime > 0 && !cd.has(r.SkillId)) cd.set(r.SkillId, r.PVECoolTime);
const aoyi = read('SkillAoyiTable.json');
for (const id of Object.keys(skills)) {
  const k = skills[id]; if (!(k.SlotPositionId ?? []).some(x => x === 7 || x === 8) && !aoyi[id]) continue;
  const n = clean(skillsEn[id]?.Name || k.Name); if (!latin(n) || !cd.get(+id)) continue;
  out.push(['I', id, n, icon(skillsEn[id]?.Icon || k.Icon), cd.get(+id)].join('\t'));
}
const kind = JSON.parse(fs.readFileSync(kinds, 'utf8'));
for (const [id, m] of Object.entries(read('MonsterTable.json'))) {
  const n = clean(m.Name), k = kind[id] ?? 0; if (!latin(n) || k === 0) continue; // only bosses and elites: the rest count as common
  out.push(['M', id, k, n].join('\t'));
}
fs.writeFileSync(path.join(here, '..', 'src', 'Medidor.dat'), zlib.gzipSync(out.join('\n'), { level: 9 }));
console.log(out.length, 'rows,', out.filter(l => l[0] === 'K' && !l.endsWith('\t')).length, 'skills with icon');
