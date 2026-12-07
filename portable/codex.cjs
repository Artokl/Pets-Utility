// Use the OS protocol association, never a developer-specific install path.
'use strict';
const fs=require('node:fs'),path=require('node:path');
const missing='Codex не найден или не зарегистрирован для ссылок codex://. Питомец работает самостоятельно. Запрос сохранён — его можно скопировать и отправить после установки Codex.';
const standalone='Codex не найден. Питомец работает самостоятельно. Для создания питомцев и анимаций нужен настольный Codex. Если он установлен — проверь регистрацию ссылок codex://.';
function uri(prompt){return 'codex://threads/new?prompt='+encodeURIComponent(prompt);}
async function probe(app,exists=fs.existsSync){try{const info=await app.getApplicationInfoForProtocol('codex://threads/new');const name=String(info?.name||'').trim(),target=String(info?.path||'').trim();if(!target||!path.isAbsolute(target)||!exists(target))return {checked:true,available:false,message:standalone};return {checked:true,available:true,handler:name,message:'Codex установлен и доступен для открытия запросов'+(name?' · '+name:'')};}catch{return {checked:true,available:false,message:standalone};}}
module.exports={uri,probe,missing};
