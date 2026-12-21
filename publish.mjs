// node publish.mjs <version> [output folder]
// Builds both forms, packs and signs them, and leaves in the output folder what goes in the release.
// SIGNING_DIR: folder outside the repository with private.pem and, optionally, banned.txt (words that must not end up in the files).
import { execFileSync as run } from 'node:child_process';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.dirname(fileURLToPath(import.meta.url)), version = process.argv[2], out = path.resolve(process.argv[3] || path.join(root, 'dist'));
const signing = process.env.SIGNING_DIR;
if (!/^\d+\.\d+\.\d+$/.test(version || '')) throw Error('missing version, for example 1.1.0');
if (!signing) throw Error('SIGNING_DIR is not set');

const NAME = 'BPSR Lala Overlay', folder = path.join(out, NAME), single = path.join(out, 'single');
const FILES = ['LalaOverlay.exe', 'LalaOverlay.dll', 'ZstdSharp.dll', 'LalaOverlay.runtimeconfig.json', 'LalaOverlay.deps.json', 'README.txt'];
fs.mkdirSync(folder, { recursive: true }); fs.mkdirSync(single, { recursive: true });
const publish = (dir, one) => run('dotnet', ['publish', '-c', 'Release', `-p:Version=${version}`, `-p:PublishSingleFile=${one}`, '-o', dir], { cwd: path.join(root, 'src'), stdio: ['ignore', 'ignore', 'inherit'] });
publish(folder, false); publish(single, true);
fs.copyFileSync(path.join(root, 'README.txt'), path.join(folder, 'README.txt'));

const list = path.join(signing, 'banned.txt');
const banned = fs.existsSync(list) ? fs.readFileSync(list, 'utf8').split(/\r?\n/).filter(Boolean).map(w => new RegExp(w, 'i')) : [];
for (const f of [...FILES.map(f => path.join(folder, f)), path.join(single, 'LalaOverlay.exe')]) {
  const d = fs.readFileSync(f);
  for (const text of [d.toString('latin1'), d.toString('utf16le'), d.subarray(1).toString('utf16le')])
    for (const word of banned) if (word.test(text)) throw Error(`${f} contains ${word}`);
}

const zip = path.join(out, 'LalaOverlay.zip'), exe = path.join(out, 'LalaOverlay.exe');
fs.copyFileSync(path.join(single, 'LalaOverlay.exe'), exe);
run(path.join(process.env.SystemRoot, 'System32', 'tar.exe'), ['-a', '-c', '-f', zip, '-C', out, ...FILES.map(f => `${NAME}/${f}`)]);
const hash = f => crypto.createHash('sha256').update(fs.readFileSync(f)).digest('hex'), zipHash = hash(zip), exeHash = hash(exe);
const signature = crypto.sign('sha256', Buffer.from([version, zipHash, exeHash].join('\n')), { key: fs.readFileSync(path.join(signing, 'private.pem')), dsaEncoding: 'ieee-p1363' }).toString('base64');
fs.writeFileSync(path.join(out, 'version.json'), JSON.stringify({ version, zip: zipHash, exe: exeHash, signature }, null, 1));
console.log(version, 'zip', fs.statSync(zip).size, 'exe', fs.statSync(exe).size);
