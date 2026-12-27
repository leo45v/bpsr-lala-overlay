// node pack.mjs — leaves each table (.dat) packed in packed\ with its smallest size; the program carries those and Pack.cs opens them.
// The build runs it by itself when a table changes.
// Rows of the same kind go together and column by column (the numbers as what they add to the one above), that packs much better than line by line.
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url)), out = path.join(here, 'packed'), k = zlib.constants;
const press = (b, quality) => zlib.brotliCompressSync(b, { params: { [k.BROTLI_PARAM_QUALITY]: quality, [k.BROTLI_PARAM_LGWIN]: 24, [k.BROTLI_PARAM_SIZE_HINT]: b.length } });
const number = /^(0|-?[1-9]\d{0,14})$/;

fs.mkdirSync(out, { recursive: true });
for (const f of fs.readdirSync(here).filter(f => f.endsWith('.dat'))) {
  let d = fs.readFileSync(path.join(here, f));
  if (d[0] === 0x1f && d[1] === 0x8b) d = zlib.gunzipSync(d);
  const rows = d.toString('utf8').split('\n').map(l => l.split('\t')), parts = [String(d.length)];
  for (let i = 0, j; i < rows.length; i = j) {
    for (j = i; j < rows.length && rows[j][0] === rows[i][0];) j++;
    const run = rows.slice(i, j), n = Math.max(...run.map(r => r.length)), cols = [];
    let how = '';
    for (let c = 0; c < n; c++) {
      const plain = run.map(r => r[c] ?? '\x01');
      const steps = plain.every(v => number.test(v)) ? plain.map((v, a) => a ? v - plain[a - 1] : v) : null;
      const step = steps && press(Buffer.from(steps.join('\n')), 5).length < press(Buffer.from(plain.join('\n')), 5).length;
      how += step ? '+' : '=';
      cols.push(...(step ? steps : plain));
    }
    parts.push(`${run.length} ${how}`, ...cols);
  }
  fs.writeFileSync(path.join(out, f + '.br'), press(Buffer.from(parts.join('\n') + '\n'), 11));
}
