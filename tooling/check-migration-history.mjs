import {execFileSync} from 'node:child_process';
import fs from 'node:fs';
const [base] = process.argv.slice(2);
if (!base) throw new Error('Base commit is required');
const directory = 'backend/src/Daqeeqa.Infrastructure/Persistence/Migrations/';
const old = execFileSync('git',['ls-tree','-r','--name-only',base,'--',directory],{encoding:'utf8'}).trim().split('\n').filter(Boolean);
const immutable = old.filter(p=>/\/\d{14}_.+\.cs$/.test(p));
if (!immutable.length) throw new Error('Baseline migration missing from comparison base');
for (const p of immutable) {
  const before = execFileSync('git',['show',base+':'+p]);
  if (!fs.existsSync(p) || !before.equals(fs.readFileSync(p))) throw new Error('Existing migration changed or removed: '+p);
}
console.log('Immutable migrations: PASS ('+immutable.length+' files)');
