import fs from 'node:fs';
import path from 'node:path';
import {execFileSync} from 'node:child_process';
const apps = ['customer','courier','admin'].map(name=>({name,dir:'apps/'+name,kind:'app'}));
const targets=[...apps,{name:'design_system',dir:'packages/design_system',kind:'package'}];
const base = process.argv[2];
function trackedAtBase(file) {
  if (!base) return false;
  try { execFileSync('git',['cat-file','-e',base+':'+file],{stdio:'ignore'}); return true; }
  catch { return false; }
}
function hasTest(dir) {
  if (!fs.existsSync(dir)) return false;
  return fs.readdirSync(dir,{withFileTypes:true}).some(e=>e.isDirectory()?hasTest(path.join(dir,e.name)):e.name.endsWith('_test.dart'));
}
const active=[];
const deferred=[];
for (const target of targets) {
  const {dir,kind,name}=target;
  const manifest=dir+'/pubspec.yaml';
  if (!fs.existsSync(manifest)) {
    if (trackedAtBase(manifest) || fs.existsSync(dir+'/lib') || fs.existsSync(dir+'/android') || fs.existsSync(dir+'/test'))
      throw new Error('Incomplete or removed Flutter scaffold: '+dir);
    deferred.push(name);
    continue;
  }
  if (!fs.existsSync(dir+'/lib') || !hasTest(dir+'/test')) throw new Error('Flutter target requires lib and actual *_test.dart: '+dir);
  if (kind==='app' && (!fs.existsSync(dir+'/lib/main.dart') || !fs.existsSync(dir+'/android'))) throw new Error('Android app scaffold incomplete: '+dir);
  active.push(target);
}
const result={active,deferred};
console.log(JSON.stringify(result));
if (process.env.GITHUB_OUTPUT) {
  fs.appendFileSync(process.env.GITHUB_OUTPUT,'matrix='+JSON.stringify({include:active})+'\n');
  fs.appendFileSync(process.env.GITHUB_OUTPUT,'has_targets='+(active.length>0)+'\n');
}
if (process.env.GITHUB_STEP_SUMMARY) {
  fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY,'## Flutter qualification inventory\n\nActive: '+(active.map(t=>t.name).join(', ')||'none')+'\n\nNot qualified / not scaffolded: '+(deferred.join(', ')||'none')+'\n');
}
