import { contextBridge, ipcRenderer } from "electron";

const api = {
    platform: process.platform,
    getAppMetadata: () => ipcRenderer.invoke("peonyai:app-metadata"),
    getHostConnection: () => ipcRenderer.invoke("peonyai:host-connection"),
    selectDirectory: () => ipcRenderer.invoke("peonyai:select-directory"),
    openPath: (targetPath: string) => ipcRenderer.invoke("peonyai:open-path", targetPath),
    openExternal: (url: string) => ipcRenderer.invoke("peonyai:open-external", url),
    saveSecret: (key: string, value: string) => ipcRenderer.invoke("peonyai:secret-save", key, value),
    loadAllSecrets: () => ipcRenderer.invoke("peonyai:secret-load-all"),
    deleteSecret: (key: string) => ipcRenderer.invoke("peonyai:secret-delete", key),
};

contextBridge.exposeInMainWorld("peonyai", api);
