'use strict';
const {contextBridge, ipcRenderer} = require('electron');
contextBridge.exposeInMainWorld('pets', {
  invoke: (action, data)=>ipcRenderer.invoke('pets-action', action, data),
  onPage: callback=>{const listener=(_event,page)=>callback(page);ipcRenderer.on('pets-open-page',listener);return ()=>ipcRenderer.removeListener('pets-open-page',listener);},
  onState: callback=>{const listener=(_event,data)=>callback(data);ipcRenderer.on('pets-state',listener);return ()=>ipcRenderer.removeListener('pets-state',listener);},
});
