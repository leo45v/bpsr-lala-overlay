// Builds the table of foods and serums (src/Comida.dat): what kind each one is, how long it lasts and what it gives.
// The data comes from ZDPS (MIT, https://github.com/Blue-Protocol-Source/BPSR-ZDPS), file Data/BuffTable.json.
// Usage: node tools/comida-datos.mjs <BuffTable.json>
import fs from 'node:fs';
import path from 'node:path';

const file = process.argv[2];
if (!file) { console.error('usage: node tools/comida-datos.mjs <BuffTable.json>'); process.exit(1); }
const all = Object.values(JSON.parse(fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '')));
const feasts = new Set([2010003, 2010022, 2010024, 965208]);
const element = { Fire: 'fuego', Ice: 'hielo', Forest: 'bosque', Wind: 'viento', Rock: 'roca', Thunder: 'trueno', Light: 'luz', Dark: 'oscuridad' };

const tidy = s => s.replace(/[\u200b\t\r\n]+/g, ' ').replace(/\uFF01/g, '!').replace(/^When delicious food.*?effect! /, '').replace(/^Additional /, '')
  .replace(/Physical Attack/g, 'ATK').replace(/Magic Att?a?ck/g, 'MATK').replace(/([a-zA-Z])\+/g, '$1 +').replace(/\u2013/g, '-').replace(/\(\S+\)/g, '')
  .replace(/,? ?(Damage to Elite and Above Targets|DMG to Elites or stronger enemies) \+(\d+%)/i, ', +$2 damage to elites and bosses')
  .replace(/,? ?DMG \+(\d+%) against Elite or stronger enemies/i, ', +$1 damage to elites and bosses')
  .replace(/,? ?DMG taken from Elites? or stronger enemies -(\d+%)/i, ', -$1 damage from elites and bosses')
  .replace(/^Restores ([\d,.]+%?) HP per second$/, '$1 HP per second').replace(/Adaptive Strength\/Intellect\/Agility/, 'Main stat').replace(/Strength ?\/ ?Intellect ?\/ ?Agility/, 'Main stat')
  .replace(/restores? (\d+%) of (Max )?HP per second/, '$1 HP per second').replace(/!+$/, '').replace(/\.$/, '').replace(/\s+/g, ' ').trim();
const spanish = s => s
  .replace(/damage to elites and bosses/, 'de daño a élites y jefes').replace(/damage from elites and bosses/, 'de daño recibido de élites y jefes')
  .replace(/HP per second/, 'de vida por segundo').replace(/^MATK/, 'Ataque mágico').replace(/^ATK/, 'Ataque físico').replace(/^Armor/, 'Armadura').replace(/^Endurance/, 'Aguante')
  .replace(/^(\w+) (Strength|Resistance) \+/, (t, e, k) => element[e] ? `${k === 'Strength' ? 'Fuerza' : 'Resistencia'} de ${element[e]} +` : t)
  .replace(/^PHY Boost/, 'Potencia física').replace(/^MAG Boost/, 'Potencia mágica').replace(/Main stat/, 'Stat principal').replace(/^Strength/, 'Fuerza').replace(/^Intellect/, 'Intelecto').replace(/^Agility/, 'Agilidad')
  .replace(/Final DMG Reduction/, 'Reducción final de daño').replace(/Final DMG/, 'Daño final').replace(/Max HP/, 'Vida máxima').replace(/\bLuck\b/, 'Suerte').replace(/\bCrit\b/, 'Crítico').replace(/\bHaste\b/, 'Prisa').replace(/\bMastery\b/, 'Maestría').replace(/\bVersatility\b/, 'Versatilidad');

const out = [];
for (const b of all) {
  const id = +b.Id, secs = b.DestroyParam?.[0]?.[1] ?? 0;
  const kind = id > 2032000 && id < 2033000 && secs === 1800 ? 'F' : id > 2033000 && id < 2034000 && secs === 600 ? 'S' : feasts.has(id) || id > 2010070 && id < 2010090 ? 'X' : '';
  if (!kind) continue;
  const en = tidy(b.Desc ?? ''); out.push([id, kind, secs, en, spanish(en)].join('\t'));
}
const here = path.dirname(new URL(import.meta.url).pathname.replace(/^\/(\w:)/, '$1'));
fs.writeFileSync(path.join(here, '..', 'src', 'Comida.dat'), out.join('\n'));
console.log(out.length, 'foods and serums');
