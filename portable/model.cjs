'use strict';
const fs = require('node:fs');
const path = require('node:path');
const {createHash} = require('node:crypto');

const STOCK = ['codex', 'dewey', 'fireball', 'hoots', 'rocky', 'seedy', 'stacky', 'bsod', 'null-signal'];
const definitions = [
  ['idle', 'Покой', 0, [1680,660,660,840,840,1920]],
  ['running-right', 'Движение вправо', 1, [120,120,120,120,120,120,120,220]],
  ['running-left', 'Движение влево', 2, [120,120,120,120,120,120,120,220]],
  ['waving', 'Приветствие', 3, [140,140,140,280]],
  ['jumping', 'Прыжок', 4, [140,140,140,140,280]],
  ['failed', 'Неудача', 5, [140,140,140,140,140,140,140,240]],
  ['waiting', 'Ждёт тебя', 6, [150,150,150,150,150,260]],
  ['running', 'Работа', 7, [120,120,120,120,120,220]],
  ['review', 'Размышление / результат', 8, [150,150,150,150,150,280]],
  ['climb-up', 'Подъём', 1, [120,120,120,120,120,120,120,220]],
  ['climb-down', 'Спуск', 2, [120,120,120,120,120,120,120,220]],
  ['joy', 'Радость', 4, [140,140,140,140,280]],
];
const ANIMATIONS = definitions.map(([key,title,row,durations])=>({key,title,row,durations}));
const TRIGGERS = [
  ['working','Работа','Пока идёт ответ. Паузы между инструментами остаются работой.'],
  ['thinking','Размышление','Короткая реакция на запись reasoning. Точного чтения надписи «Думаю» нет.'],
  ['ready','Ответ готов','Успешное завершение ответа, затем покой.'],
  ['failed','Неудача','Прерывание или ошибка, в том числе исчерпание лимита.'],
  ['idle','Покой','Нет активного ответа. Можно следить за указателем.'],
  ['waiting','Ждёт тебя','Включается вручную. Автоматического распознавания разрешений нет.'],
  ['greeting','Приветствие','При запуске приложения, если сейчас нет работы.'],
  ['hover','Наведение','Указатель над питомцем в покое.'],
  ['click','Щелчок','Короткое нажатие; двойной щелчок открывает панель.'],
  ['drag-right','Перетаскивание вправо','Движение длится весь жест.'],
  ['drag-left','Перетаскивание влево','Движение длится весь жест.'],
  ['drag-up','Перетаскивание вверх','Можно назначить универсальный подъём или свои кадры.'],
  ['drag-down','Перетаскивание вниз','Можно назначить универсальный спуск или свои кадры.'],
].map(([key,title,description])=>({key,title,description}));

function safePath(root, relative) {
  if(typeof relative!=='string'||!relative||relative.includes('\\')||relative.includes(':')||relative.split('/').some(s=>s==='.'||s==='..')||path.isAbsolute(relative))throw Error('Недопустимый путь');
  const resolved=path.resolve(root,relative),prefix=path.resolve(root)+path.sep;
  if(!resolved.startsWith(prefix))throw Error('Путь вне библиотеки');
  if(fs.existsSync(resolved)&&!fs.realpathSync(resolved).startsWith(fs.realpathSync(root)+path.sep))throw Error('Внешняя ссылка запрещена');
  return resolved;
}
function atomicJson(file, value) {fs.mkdirSync(path.dirname(file),{recursive:true});const temp=file+'.tmp';fs.writeFileSync(temp,JSON.stringify(value,null,2));fs.renameSync(temp,file);}
function readJson(file,fallback) {try{return JSON.parse(fs.readFileSync(file,'utf8').replace(/^\uFEFF/,''));}catch{return fallback;}}
function pngSize(file) {const fd=fs.openSync(file,'r');try{const bytes=Buffer.alloc(24);if(fs.readSync(fd,bytes,0,24,0)!==24||!bytes.subarray(0,8).equals(Buffer.from([137,80,78,71,13,10,26,10])))throw Error('Ожидается PNG');return {width:bytes.readUInt32BE(16),height:bytes.readUInt32BE(20)};}finally{fs.closeSync(fd);}}
function validatePet(root, pet) {if(!pet||!/^[a-zA-Z0-9_-]+$/.test(pet.Id)||typeof pet.Name!=='string'||!pet.Name.trim()||pet.Name.length>100)throw Error('Неверные данные питомца');const file=safePath(root,pet.SpriteFile);const size=pngSize(file);if(size.width!==1536||![1872,2288].includes(size.height))throw Error('Нужен атлас 1536 × 1872 или 1536 × 2288');return {...pet,Rows:size.height/208};}
function validateAnimation(root, value, petIds) {if(!value||!/^anim_[A-Za-z0-9_-]+$/.test(value.Id)||!petIds.includes(value.PetId)||typeof value.Name!=='string'||!value.Name.trim()||value.Name.length>100||value.FrameMilliseconds<40||value.FrameMilliseconds>2000)throw Error('Неверное описание анимации');const size=pngSize(safePath(root,value.SpriteFile));if(size.height!==208||size.width%192||size.width/192!==value.Count||value.Count<2||value.Count>64)throw Error('Нужна горизонтальная лента из 2–64 кадров 192 × 208');return value;}
function validateRule(rule,settings,animations) {if(!rule||typeof rule.Name!=='string'||!rule.Name.trim()||!TRIGGERS.some(t=>t.key===rule.Trigger)||!animations.some(a=>a.key===rule.Animation))throw Error('Проверь имя, событие и анимацию');if(rule.PetId!==settings.SelectedPetId)throw Error('Правило другого питомца');if(!Number.isFinite(rule.DelaySeconds)||rule.DelaySeconds<0||rule.DelaySeconds>3600||!Number.isFinite(rule.Seconds)||rule.Seconds<0||rule.Seconds>3600)throw Error('Время должно быть от 0 до 3600 секунд');if(rule.Trigger.startsWith('drag-')&&(rule.DelaySeconds!==0||rule.Seconds!==0))throw Error('Перетаскивание длится весь жест без задержки');if(['greeting','hover','click'].includes(rule.Trigger)&&(!rule.Seconds||rule.DelaySeconds))throw Error('Для жеста нужна длительность, без задержки');if(settings.Rules.some(r=>r.Id!==rule.Id&&r.PetId===rule.PetId&&r.Trigger===rule.Trigger&&r.Enabled&&rule.Enabled))throw Error('Для этого события уже включено правило');return rule;}

class ActivityState {
  constructor(){this.clear();}
  clear(){this.active=false;this.failed=false;this.turn='';this.pending=new Set();this.completed=0;this.reasoning=0;this.work=0;this.workUntil=0;this.failureCode='';}
  touch(now){this.work=now;this.reasoning=0;this.workUntil=now+3000;}
  feed(entry){const p=entry?.payload;if(!p)return;const now=Date.parse(entry.timestamp)||Date.now();if(entry.type==='response_item'){
    if(p.type==='reasoning'){if(this.active)this.reasoning=now;return;}
    if(p.type==='message'&&p.role==='assistant'){if(this.active)this.touch(now);return;}
    if(['function_call','custom_tool_call','function_call_output','custom_tool_call_output'].includes(p.type)&&p.call_id){if(p.type.endsWith('_output'))this.pending.delete(p.call_id);else this.pending.add(p.call_id);this.touch(now);}return;
  }if(entry.type!=='event_msg')return;if(p.type==='task_started'){this.clear();this.active=true;this.turn=p.turn_id||'';this.touch(now);return;}if(!['task_complete','task_failed','turn_aborted'].includes(p.type))return;if(p.turn_id&&this.turn&&p.turn_id!==this.turn)return;this.active=false;this.pending.clear();this.completed=now;this.failed=p.type!=='task_complete'||(p.error!=null&&(typeof p.error!=='string'||p.error.trim()!==''))||['failed','error'].includes(p.status);this.failureCode=p.error?.codex_error_info||p.error?.code||'';}
  phase(enabled,now=Date.now()){if(this.active)return enabled&&!this.pending.size&&now>=this.workUntil&&this.reasoning>this.work&&now-this.reasoning<3000?'thinking':'working';if(this.failed&&now-this.completed<8000)return 'failed';if(this.completed&&now-this.completed<6000)return 'ready';return 'idle';}
}
class Journal {
  constructor(file){this.file=file;this.position=0;this.partial='';this.decoder=new TextDecoder();this.state=new ActivityState();this.error='';}
  poll(){if(!this.file){this.error='Выбери журнал чата';return;}try{const stat=fs.statSync(this.file);if(stat.size<this.position){this.position=0;this.partial='';this.decoder=new TextDecoder();this.state.clear();}const fd=fs.openSync(this.file,'r');try{const bytes=Buffer.alloc(65536);let read;while((read=fs.readSync(fd,bytes,0,bytes.length,this.position))>0){this.position+=read;this.partial+=this.decoder.decode(bytes.subarray(0,read),{stream:true});const lines=this.partial.split('\n');this.partial=lines.pop();for(const line of lines){try{this.state.feed(JSON.parse(line));}catch{}}if(this.partial.length>67108864)throw Error('Слишком большая запись журнала');}}finally{fs.closeSync(fd);}this.error='';}catch(e){this.error=e.message;}}
}
class Direction {
  constructor(){this.begin(0,0);}
  begin(x,y){this.x=x;this.y=y;this.trigger='drag-right';}
  update(x,y){const dx=x-this.x,dy=y-this.y,ax=Math.abs(dx),ay=Math.abs(dy);if(Math.max(ax,ay)<6)return this.trigger;let vertical=['drag-up','drag-down'].includes(this.trigger);if(ay>ax*1.35)vertical=true;else if(ax>ay*1.35)vertical=false;this.trigger=vertical?(dy<0?'drag-up':'drag-down'):(dx<0?'drag-left':'drag-right');this.x=x;this.y=y;return this.trigger;}
}
class RuleClock {
  resolve(settings,trigger,now=Date.now()){const key=settings.SelectedPetId+':'+trigger;if(key!==this.key){this.key=key;this.entered=now;}if(!settings.Auto)return null;return settings.Rules.find(r=>r.Enabled&&r.PetId===settings.SelectedPetId&&r.Trigger===trigger&&now-this.entered>=r.DelaySeconds*1000&&(!r.Seconds||now-this.entered<(r.DelaySeconds+r.Seconds)*1000))||null;}
}
function frame(animation,elapsed){let phase=elapsed%animation.durations.reduce((a,b)=>a+b,0);for(let n=0;n<animation.durations.length;n++){if(phase<animation.durations[n])return n;phase-=animation.durations[n];}return 0;}
function pose(key,elapsed){const phase=elapsed%900/900,beat=Math.sin(phase*Math.PI*2);if(['climb-up','climb-down'].includes(key))return {y:(key==='climb-up'?-1:1)*3*beat,angle:3*beat,scale:1};if(key==='joy')return {y:-10*Math.sin(Math.PI*phase)**2,angle:4*beat,scale:1+.025*Math.sin(Math.PI*phase)};return {y:0,angle:0,scale:1};}
function repository(value){value=String(value||'').trim().replace(/\/$/,'').replace(/^https:\/\/github\.com\//i,'').replace(/\.git$/,'');if(!/^[A-Za-z0-9][A-Za-z0-9_.-]*\/[A-Za-z0-9][A-Za-z0-9_.-]*$/.test(value))throw Error('Укажи владелец/репозиторий');return value;}
function releases(data,repo,platform){repo=repository(repo);if(!Array.isArray(data))throw Error('Неожиданный ответ GitHub');const name=platform==='darwin'?'PetsUtility-macOS.dmg':'PetsUtility-Linux.AppImage';return data.filter(r=>!r.draft&&!r.prerelease&&/^v?\d+\.\d+\.\d+$/.test(r.tag_name)).flatMap(r=>{const asset=r.assets?.find(a=>a.name===name);if(!asset||!/^sha256:[a-f0-9]{64}$/i.test(asset.digest||''))return [];const u=new URL(asset.browser_download_url);if(u.protocol!=='https:'||u.hostname!=='github.com'||u.username||u.password||!u.pathname.toLowerCase().startsWith('/'+repo.toLowerCase()+'/releases/download/'))return [];return [{version:r.tag_name.replace(/^v/,''),notes:r.body||'',url:`https://github.com/${repo}/releases/tag/${encodeURIComponent(r.tag_name)}`,asset:name,download:asset.browser_download_url,digest:asset.digest.slice(7)}];}).sort((a,b)=>compare(b.version,a.version));}
function compare(a,b){const x=a.split('.').map(Number),y=b.split('.').map(Number);for(let i=0;i<3;i++){if(x[i]!==y[i])return x[i]-y[i];}return 0;}
function digest(file){return createHash('sha256').update(fs.readFileSync(file)).digest('hex');}
function beginVersion(settings,version){const first=settings.LastSeenAppVersion!==version;settings.LastSeenAppVersion=version;return first;}
function newer(releases,version){return releases.find(r=>compare(r.version,version)>0)||null;}
module.exports={beginVersion,newer,STOCK,ANIMATIONS,TRIGGERS,safePath,atomicJson,readJson,pngSize,validatePet,validateAnimation,validateRule,ActivityState,Journal,Direction,RuleClock,frame,pose,repository,releases,compare,digest};
