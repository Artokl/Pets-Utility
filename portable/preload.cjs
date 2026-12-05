'use strict';
const {contextBridge, ipcRenderer} = require('electron');
contextBridge.exposeInMainWorld('pets', {
  invoke: (action, data)=>ipcRenderer.invoke('pets-action', action, data),
  onState: callback=>{const listener=(_event,data)=>callback(data);ipcRenderer.on('pets-state',listener);return ()=>ipcRenderer.removeListener('pets-state',listener);},
});
