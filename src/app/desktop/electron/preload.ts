import { contextBridge, ipcRenderer } from "electron";

const api = {
    platform: process.platform,
    getAppMetadata: () => ipcRenderer.invoke("peonyai:app-metadata"),
    selectDirectory: () => ipcRenderer.invoke("peonyai:select-directory"),
    openExternal: (url: string) => ipcRenderer.invoke("peonyai:open-external", url),
};

contextBridge.exposeInMainWorld("peonyai", api);
