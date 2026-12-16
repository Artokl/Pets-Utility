// Read the desktop's selected local chat. Never select by journal modification time.
'use strict';
const fs=require('node:fs'),path=require('node:path');
function value(data){if(data==null)return '';if(typeof data==='string')return data;if(typeof data==='object'&&Object.hasOwn(data,'route')&&(data.route==null||typeof data.route==='string'))return data.route||'';throw Error('Unknown Codex route format');}
function route(home){const file=path.join(home,'.codex-global-state.sqlite');if(fs.existsSync(file)){const {DatabaseSync}=require('node:sqlite');const db=new DatabaseSync(file,{readOnly:true});try{const rows=db.prepare("SELECT scope,key,value FROM settings WHERE key IN ('electron-renderer-content-owner','desktop-last-route-v1')").all();const owner=rows.find(r=>r.scope==='global'&&r.key==='electron-renderer-content-owner');const routes=rows.filter(r=>r.key==='desktop-last-route-v1');const selected=owner?routes.find(r=>r.scope==='electron-owner-atoms:'+JSON.parse(owner.value)):routes.length===1?routes[0]:null;if(!selected)throw Error('No selected route');return value(JSON.parse(selected.value));}finally{db.close();}}const data=JSON.parse(fs.readFileSync(path.join(home,'.codex-global-state.json'),'utf8')),owner=data['electron-renderer-content-owner'];const stored=data['electron-owner-atoms:'+owner]?.['desktop-last-route-v1'];if(stored===undefined)throw Error('No selected route');return value(stored);}
function id(route){return /^\/local\/([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})(?:[/?#]|$)/i.exec(route||'')?.[1].toLowerCase()||'';}
function files(dir){if(!fs.existsSync(dir))return [];let entries;try{entries=fs.readdirSync(dir,{withFileTypes:true});}catch{return [];}let result=[];for(const entry of entries){if(entry.isSymbolicLink())continue;const file=path.join(dir,entry.name);if(entry.isDirectory())result.push(...files(file));else if(entry.name.endsWith('.jsonl'))result.push(file);}return result;}
function mainChat(file,thread){let fd;try{fd=fs.openSync(file,'r');const bytes=Buffer.alloc(65536),count=fs.readSync(fd,bytes,0,bytes.length,0);const line=JSON.parse(bytes.subarray(0,count).toString('utf8').split('\n')[0]),p=line.payload;return line.type==='session_meta'&&String(p?.id||'').toLowerCase()===thread&&p.agent_path==null&&!(p.source&&typeof p.source==='object')&&!['subagent','guardian_review'].includes(p.thread_source);}catch{return false;}finally{if(fd!==undefined)fs.closeSync(fd);}}
function latest(home,id){
  for(const folder of ['sessions','archived_sessions']){
    const candidates=files(path.join(home,folder))
      .filter(file=>path.basename(file).toLowerCase().includes(id))
      .map(file=>({file,time:fs.statSync(file,{throwIfNoEntry:false})?.mtimeMs??0}))
      .sort((a,b)=>b.time-a.time||b.file.localeCompare(a.file));
    const match=candidates.find(entry=>mainChat(entry.file,id));
    if(match)return match.file;
  }
  return '';
}
class ActiveChat{constructor(){this.id='';this.file='';this.scanAt=0;this.status='';}resolve(home){try{const selected=id(route(home));if(!selected){this.id=this.file='';this.status='В открытом разделе нет локального чата';return {resolved:true,file:''};}if(selected!==this.id){this.id=selected;this.file='';this.scanAt=0;}if(this.file&&!fs.existsSync(this.file))this.file='';if(Date.now()>=this.scanAt){this.scanAt=Date.now()+2000;this.file=latest(home,selected);}this.status=this.file?'Следую за открытым чатом Codex':'Журнал открытого чата ещё не появился';return {resolved:true,file:this.file};}catch{this.status='Не удалось прочитать открытый чат; повторяю проверку';return {resolved:false};}}}
module.exports={ActiveChat,id,route};
