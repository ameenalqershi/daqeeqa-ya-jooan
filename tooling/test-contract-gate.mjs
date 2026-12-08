import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import {spawnSync} from 'node:child_process';
const original = JSON.parse(fs.readFileSync('contracts/openapi/v1.json','utf8'));
const temp = fs.mkdtempSync(path.join(os.tmpdir(),'daqeeqa-contract-'));
try {
  const old = path.join(temp,'old.json'), next = path.join(temp,'next.json');
  fs.writeFileSync(old, JSON.stringify(original));
  const check=(modify, expected)=>{
    const candidate=structuredClone(original); modify(candidate);
    fs.writeFileSync(next, JSON.stringify(candidate));
    const result=spawnSync(process.execPath,['tooling/check-contract-compat.mjs',old,next]);
    assert.equal(result.status===0,expected, result.stderr.toString());
  };
  check(()=>{},true);
  check(s=>{delete s.paths['/api/v1/system/info'];},false);
  check(s=>{s.components.schemas.Money.properties.amountMinor.type='number';},false);
  check(s=>{s.components.schemas.SystemInfo.required.pop();},false);
  check(s=>{s.components.parameters.IfMatch.required=false;},false);
  check(s=>{s.components.schemas.Additive={type:'object',properties:{},additionalProperties:false};},true);
  console.log('6/6 compatibility gate probes passed');
} finally { fs.rmSync(temp,{recursive:true,force:true}); }
