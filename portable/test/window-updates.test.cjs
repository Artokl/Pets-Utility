// Exercise the real main-process lifecycle with native APIs and GitHub responses replaced.
'use strict';
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),os=require('node:os'),vm=require('node:vm');
const {EventEmitter}=require('node:events'),{createRequire}=require('node:module');
const mainFile=path.resolve(__dirname,'../main.cjs');
const flush=()=>new Promise(resolve=>setImmediate(resolve));
function fixture(t){
 const root=fs.mkdtempSync(path.join(os.tmpdir(),'pets-update-opening-'));t.after(()=>fs.rmSync(root,{recursive:true,force:true}));
 const windows=[],notifications=[],requests=[],opened=[],timers=[],handlers=new Map(),app=new EventEmitter();
 Object.assign(app,{commandLine:{appendSwitch(){}},setName(){},getPath:()=>root,getVersion:()=> '0.8.3',requestSingleInstanceLock:()=>true,whenReady:()=>({then:()=>({catch(){}})}),quit(){}});
 class Window extends EventEmitter{
  constructor(options){super();this.visible=options.show;this.minimized=false;this.bounds=options;this.messages=[];this.webContents=new EventEmitter();this.webContents.id=windows.length+1;this.webContents.setWindowOpenHandler=()=>{};this.webContents.send=(...args)=>this.messages.push(args);windows.push(this);}
  async loadFile(){} isVisible(){return this.visible;}isMinimized(){return this.minimized;}isDestroyed(){return false;}
  show(){if(!this.visible){this.visible=true;this.emit('show');}}hide(){this.visible=false;this.emit('hide');}focus(){}
  minimize(){this.minimized=true;this.emit('minimize');}restore(){this.minimized=false;this.show();this.emit('restore');}
  setBounds(bounds){this.bounds=bounds;}setOpacity(){}setAlwaysOnTop(){}getPosition(){return [this.bounds.x,this.bounds.y];}
 }
 class Tray extends EventEmitter{setToolTip(){}setContextMenu(menu){this.menu=menu;}}
 class Notification extends EventEmitter{constructor(options){super();this.options=options;notifications.push(this);}static isSupported(){return true;}show(){this.shown=true;}}
 const image={isEmpty:()=>false,resize(){return this;},setTemplateImage(){}};
 const electron={app,BrowserWindow:Window,Tray,Menu:{buildFromTemplate:x=>x,setApplicationMenu(){}},nativeImage:{createFromPath:()=>image},shell:{openExternal:async uri=>{opened.push(uri);}},clipboard:{writeText:text=>{app.copied=text;}},ipcMain:{handle:(name,handler)=>handlers.set(name,handler)},protocol:{registerSchemesAsPrivileged(){}},Notification,screen:{getPrimaryDisplay:()=>({workArea:{x:0,y:0,width:1920,height:1080}}),getAllDisplays:()=>[{workArea:{x:0,y:0,width:1920,height:1080}}]}};
 const nativeRequire=createRequire(mainFile);let respond=async()=>[];
 const context=vm.createContext({require:name=>name==='electron'?electron:nativeRequire(name),__dirname:path.dirname(mainFile),process:{platform:'linux',argv:[],env:{CODEX_HOME:root}},console,URL,AbortSignal,setTimeout,clearTimeout,setInterval:(callback,ms)=>{const timer={callback,ms,unref(){}};timers.push(timer);return timer;},clearInterval:timer=>{timer.stopped=true;},fetch:async url=>{requests.push(url);const releases=await respond();return {ok:true,json:async()=>releases};}});
 vm.runInContext(fs.readFileSync(mainFile,'utf8'),context,{filename:mainFile});
 return {context,windows,notifications,requests,opened,timers,app,invoke:(action,data)=>handlers.get('pets-action')({sender:windows[0].webContents},action,data),run:code=>vm.runInContext(code,context),respond:fn=>{respond=fn;}};
}
function release(version){const repo='Artokl/Pets-Utility';return [{tag_name:'v'+version,assets:[{name:'PetsUtility-Linux.AppImage',digest:'sha256:'+'a'.repeat(64),browser_download_url:`https://github.com/${repo}/releases/download/v${version}/PetsUtility-Linux.AppImage`}]}];}
test('Startup, tray reopening, restore and second launch all check in background',async t=>{
 const f=fixture(t);f.respond(async()=>release('0.8.4'));await f.run('init();createWindows()');await flush();assert.equal(f.requests.length,1);assert.equal(f.notifications.length,1);
 const panel=f.windows[0];assert(panel.messages.some(m=>m[0]==='pets-update-available'));
 panel.hide();f.run('showPanel()');await flush();assert.equal(f.requests.length,2);assert.equal(f.notifications.length,1,'same native toast is not repeated');assert.equal(panel.messages.filter(m=>m[0]==='pets-update-available').length,2,'offer reappears after reopening');
 panel.minimize();f.run('showPanel()');await flush();assert.equal(f.requests.length,3);assert(!panel.minimized);
 f.app.emit('second-instance');await flush();assert.equal(f.requests.length,4);
 f.notifications[0].emit('click');await flush();assert(panel.messages.some(m=>m[0]==='pets-open-page'&&m[1]==='updates'));assert.equal(f.notifications.length,1,'clicking the toast cannot cause a toast loop');
});
test('Overlapping opens share the pending check; failure can retry on next open',async t=>{
 const f=fixture(t);let reject;f.respond(()=>new Promise((resolve,r)=>{reject=r;}));await f.run('init();createWindows()');f.run('showPanel();showPanel()');assert.equal(f.requests.length,1);
 reject(Error('Offline'));await flush();assert.equal(f.notifications.length,0);assert.equal(f.run('snapshot().updateStatus'),'Offline');
 f.respond(async()=>release('0.8.4'));f.windows[0].hide();f.run('showPanel()');await flush();assert.equal(f.requests.length,2);assert.equal(f.notifications.length,1);
});
test('Disabled checks and current releases never produce an update offer',async t=>{
 const f=fixture(t);await f.run('init();settings.AutoCheckUpdates=false;createWindows()');await flush();assert.equal(f.requests.length,0);
 f.respond(async()=>release('0.8.3'));f.run('settings.AutoCheckUpdates=true;showPanel()');await flush();assert.equal(f.requests.length,1);assert.equal(f.notifications.length,0);assert.equal(f.run('snapshot().updateAvailable'),null);
 f.respond(async()=>release('0.8.4'));f.run('showPanel()');await flush();assert.equal(f.notifications.length,1);
 f.respond(async()=>release('0.8.5'));f.run('showPanel()');await flush();assert.equal(f.notifications.length,2,'a newer release gets its own notification');
});

test('All generation handoffs retain their brief without Codex and can retry after installation',async t=>{
 const f=fixture(t);f.app.getApplicationInfoForProtocol=async()=>{throw Error('No handler');};await f.run('init();createWindows()');await flush();
 for(const kind of ['create-pet','create-animation']){
  const draft=await f.invoke(kind,{description:'Тестовый персонаж или движение'});assert(fs.existsSync(draft.file));
  await assert.rejects(f.invoke('open-draft'),/Codex не найден/);assert.equal(f.opened.length,0);assert(fs.existsSync(draft.file),'missing Codex must not discard the request');
  await f.invoke('copy-draft');assert.equal(f.app.copied,draft.prompt);
 }
 const executable=path.join(f.run('root'),'Codex');fs.writeFileSync(executable,'fixture');f.app.getApplicationInfoForProtocol=async()=>({name:'Codex',path:executable});await f.invoke('open-draft');assert.equal(f.opened.length,1);assert(f.opened[0].startsWith('codex://threads/new?prompt='));
});

test('A release published while hidden in the tray gets a system notification without opening the panel',async t=>{
 const f=fixture(t);f.respond(async()=>release('0.8.3'));await f.run('init();createWindows()');await flush();const timer=f.timers.find(timer=>timer.ms===15*60*1000);assert(timer,'background polling starts by default');
 const panel=f.windows[0];panel.hide();assert.equal(f.notifications.length,0);f.respond(async()=>release('0.8.4'));await timer.callback();await flush();assert.equal(f.requests.length,2);assert.equal(f.notifications.length,1);assert(!panel.isVisible(),'checking and notifying must not open the panel');
 await timer.callback();await flush();assert.equal(f.notifications.length,1,'the same release does not notify every 15 minutes');f.run('settings.AutoCheckUpdates=false');const requests=f.requests.length;await timer.callback();assert.equal(f.requests.length,requests);
 f.app.emit('before-quit');assert(timer.stopped,'fully exiting stops background polling');
});

test('Application follows the selected chat and resets old work on a chat switch',async t=>{const f=fixture(t);await f.run('init();createWindows()');const home=f.run('root'),a='11111111-1111-4111-8111-111111111111',b='22222222-2222-4222-8222-222222222222';const dir=path.join(home,'sessions','2024','01','01');fs.mkdirSync(dir,{recursive:true});for(const id of [a,b])fs.writeFileSync(path.join(dir,'rollout-2024-01-01-'+id+'.jsonl'),JSON.stringify({type:'session_meta',payload:{id}})+'\n'+(id===a?JSON.stringify({type:'event_msg',timestamp:new Date().toISOString(),payload:{type:'task_started',turn_id:'work'}})+'\n':''));const select=id=>{fs.writeFileSync(path.join(home,'.codex-global-state.json'),JSON.stringify({'electron-renderer-content-owner':'owner','electron-owner-atoms:owner':{'desktop-last-route-v1':{route:'/local/'+id,row:{sidebarThreadLocationId:'project:test'}}}}));f.run('nextChatPoll=0;followChat()');};select(a);assert(f.run('journal.state.active'));select(b);assert(!f.run('journal.state.active'));assert(f.run('settings.SourcePath').endsWith(b+'.jsonl'));f.run('settings.FollowActiveChat=false');select(a);assert(f.run('settings.SourcePath').endsWith(b+'.jsonl'));});
