'use strict';
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const root=path.resolve(process.argv[2]||'app'),catalog=JSON.parse(fs.readFileSync(path.join(root,'library/catalog.json'),'utf8').replace(/^\uFEFF/,''));
const stock=['codex','dewey','fireball','hoots','rocky','seedy','stacky','bsod','null-signal'];
assert.deepEqual(catalog.Pets.map(p=>p.Id).sort(),stock.sort());
for(const pet of catalog.Pets){assert(!pet.IsCustom);assert(fs.existsSync(path.join(root,'library',pet.SpriteFile)));}
const settingsFile=fs.existsSync(path.join(root,'settings.default.json'))?'settings.default.json':'settings.json';
const settings=JSON.parse(fs.readFileSync(path.join(root,settingsFile),'utf8').replace(/^\uFEFF/,''));
assert.equal(settings.SelectedPetId,'codex');assert.equal(settings.SourcePath,'');assert.equal(settings.NativeWindowHandle,0);assert.deepEqual(settings.CustomAnimations,[]);assert.deepEqual(settings.Rules,[]);
if(path.basename(root)!=='app'){
  assert(!fs.existsSync(path.join(root,'library/pets/shifr')));
  if(fs.existsSync(path.join(root,'animations')))assert.equal(fs.readdirSync(path.join(root,'animations')).filter(n=>n.endsWith('.png')).length,0);
}
console.log('Verified clean distribution: 9 stock pets, no personal pet or settings');
