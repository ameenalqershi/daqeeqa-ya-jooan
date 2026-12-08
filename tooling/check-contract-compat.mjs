import fs from 'node:fs';
import assert from 'node:assert/strict';
const read=p=>JSON.parse(fs.readFileSync(p,'utf8'));
const [base,current]=process.argv.slice(2);
const old=read(base), next=read(current);
assert.equal(next.openapi,old.openapi);
assert.deepEqual(next.servers,old.servers);
for (const [path,methods] of Object.entries(old.paths))
  for (const [method,operation] of Object.entries(methods))
    assert.deepEqual(next.paths[path]?.[method],operation,'Existing operation changed: '+method+' '+path);
for (const [group,items] of Object.entries(old.components))
  for (const [name,item] of Object.entries(items))
    assert.deepEqual(next.components[group]?.[name],item,'Existing component changed: '+group+'/'+name);
console.log('Conservative v1 compatibility gate passed.');
