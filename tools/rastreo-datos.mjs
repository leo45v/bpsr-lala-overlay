// Builds the names table for buff and cooldown tracking (src/Rastreo.dat) and the list of icons to copy into iconos/.
// The data comes from resonance-logs-cn (AGPL-3.0, https://github.com/fudiyangjin/resonance-logs-cn).
// Usage: node tools/rastreo-datos.mjs <folder with resonance-logs-cn checked out or its files>
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';

const from = process.argv[2];
if (!from) { console.error('usage: node tools/rastreo-datos.mjs <resonance-logs-cn folder>'); process.exit(1); }
const read = f => JSON.parse(fs.readFileSync(path.join(from, f), 'utf8'));
const clean = s => String(s ?? '').replace(/[\t\r\n]+/g, ' ').trim();
const out = [], icons = new Set();
const icon = p => { if (!p) return ''; p = p.replace(/^\/?images\//, ''); icons.add(p); return p; };

// Buffs: every buff with an English name; the icon only for those that have one.
for (const b of read('src/lib/config/en-US/BuffName.json')) {
  const n = clean(b.NameDesign); if (!n) continue;
  out.push(['B', b.Id, n, b.SpriteFile ? icon('buff/' + b.SpriteFile) : ''].join('\t'));
}
// Class skills (English names, icons from the main table) and the skills they turn into under a buff.
const en = read('src/lib/config/en-US/class_skill_configs.json'), zh = read('src/lib/config/class_skill_configs.json');
for (const [k, c] of Object.entries(zh)) {
  const names = new Map((en[k]?.skills ?? []).map(s => [s.skillId, s.name]));
  const derived = new Map((en[k]?.derivations ?? []).map(s => [s.derivedSkillId, s.derivedName]));
  for (const s of c.skills) out.push(['S', c.classId, s.skillId, clean(names.get(s.skillId) ?? s.name), icon(s.imagePath)].join('\t'));
  for (const d of c.derivations ?? []) out.push(['V', c.classId, d.derivedSkillId, clean(derived.get(d.derivedSkillId) ?? d.derivedName), icon(d.derivedImagePath), d.sourceSkillId, d.triggerBuffBaseId].join('\t'));
  for (const b of c.defaultMonitoredBuffIds ?? []) out.push(['K', c.classId, b].join('\t'));
}
// Imagine (fantasy) skills and role skills.
const aoyi = new Map(read('src/lib/config/en-US/skill_aoyi_icons.json').map(s => [s.id, s]));
for (const s of read('src/lib/config/en-US/fantasy_skills.json')) out.push(['F', s.id, clean(s.name), aoyi.get(s.id)?.Icon ? icon('resonance_skill/' + aoyi.get(s.id).Icon) : ''].join('\t'));
const duty = new Map(read('src/lib/config/duty_skills.json').map(s => [s.skillId, s]));
for (const s of read('src/lib/config/en-US/duty_skills.json')) out.push(['D', s.skillId, clean(s.name), icon(duty.get(s.skillId)?.imagePath)].join('\t'));
// Skills with charges.
for (const [id, c] of Object.entries(read('src-tauri/meter-data/SkillChargeTable.json'))) if (c.maxCharges > 1) out.push(['C', id, c.maxCharges].join('\t'));

const here = path.dirname(new URL(import.meta.url).pathname.replace(/^\/(\w:)/, '$1'));
fs.writeFileSync(path.join(here, '..', 'src', 'Rastreo.dat'), zlib.gzipSync(out.join('\n'), { level: 9 }));
fs.writeFileSync(path.join(here, 'iconos.txt'), [...icons].sort().join('\n'));
console.log(out.length, 'rows,', icons.size, 'icons');
