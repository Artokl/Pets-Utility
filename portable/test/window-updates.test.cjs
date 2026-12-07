// Exercise the real main-process lifecycle with native APIs and GitHub responses replaced.
'use strict';
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),os=require('node:os'),vm=require('node:vm');
const {EventEmitter}=require('node:events'),{createRequire}=require('node:module');
const mainFile=path.resolve(__dirname,'../main.cjs');
const flush=()=>new Promise(resolve=>setImmediate(resolve));
function fixture(t){
 const root=fs.mkdtempSync(path.join(os.tmpdir(),'pets-update-opening-'));t.after(()=>fs.rmSync(root,{recursive:true,force:true}));
 const windows=[],notifications=[],requests=[],app=new EventEmitter();
 Object.assign(app,{commandLine:{appendSwitch(){}},setName(){},getPath:()=>root,getVersion:()=> '0.8.3',requestSingleInstanceLock:()=>true,whenReady:()=>({then:()=>({catch(){}})}),quit(){}});
 class Window extends EventEmitter{
  constructor(options){super();this.visible=options.show;this.minimized=false;this.bounds=options;this.messages=[];this.webContents=new EventEmitter();this.webContents.setWindowOpenHandler=()=>{};this.webContents.send=(...args)=>this.messages.push(args);windows.push(this);}
  async loadFile(){} isVisible(){return this.visible;}isMinimized(){return this.minimized;}isDestroyed(){return false;}
  show(){if(!this.visible){this.visible=true;this.emit('show');}}hide(){this.visible=false;this.emit('hide');}focus(){}
  minimize(){this.minimized=true;this.emit('minimize');}restore(){this.minimized=false;this.show();this.emit('restore');}
  setBounds(bounds){this.bounds=bounds;}setOpacity(){}setAlwaysOnTop(){}getPosition(){return [this.bounds.x,this.bounds.y];}
 }
 class Tray extends EventEmitter{setToolTip(){}setContextMenu(menu){this.menu=menu;}}
 class Notification extends EventEmitter{constructor(options){super();this.options=options;notifications.push(this);}static isSupported(){return true;}show(){this.shown=true;}}
 const image={isEmpty:()=>false,resize(){return this;},setTemplateImage(){}};
 const electron={app,BrowserWindow:Window,Tray,Menu:{buildFromTemplate:x=>x,setApplicationMenu(){}},nativeImage:{createFromPath:()=>image},ipcMain:{handle(){}},protocol:{registerSchemesAsPrivileged(){}},Notification,screen:{getPrimaryDisplay:()=>({workArea:{x:0,y:0,width:1920,height:1080}}),getAllDisplays:()=>[{workArea:{x:0,y:0,width:1920,height:1080}}]}};
 const nativeRequire=createRequire(mainFile);let respond=async()=>[];
 const context=vm.createContext({require:name=>name==='electron'?electron:nativeRequire(name),__dirname:path.dirname(mainFile),process:{platform:'linux',argv:[],env:{CODEX_HOME:root}},console,URL,AbortSignal,setTimeout,clearTimeout,setInterval:()=>0,fetch:async url=>{requests.push(url);const releases=await respond();return {ok:true,json:async()=>releases};}});
 vm.runInContext(fs.readFileSync(mainFile,'utf8'),context,{filename:mainFile});
 return {context,windows,notifications,requests,app,run:code=>vm.runInContext(code,context),respond:fn=>{respond=fn;}};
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
