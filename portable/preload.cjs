'use strict';
const {contextBridge, ipcRenderer} = require('electron');
contextBridge.exposeInMainWorld('pets', {
  invoke: (action, data)=>ipcRenderer.invoke('pets-action', action, data),
  onUpdateAvailable: callback=>{const listener=()=>callback();ipcRenderer.on('pets-update-available',listener);return ()=>ipcRenderer.removeListener('pets-update-available',listener);},
  onPage: callback=>{const listener=(_event,page)=>callback(page);ipcRenderer.on('pets-open-page',listener);return ()=>ipcRenderer.removeListener('pets-open-page',listener);},
  onState: callback=>{const listener=(_event,data)=>callback(data);ipcRenderer.on('pets-state',listener);return ()=>ipcRenderer.removeListener('pets-state',listener);},
});
