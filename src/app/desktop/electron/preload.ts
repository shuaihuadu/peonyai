import { contextBridge, ipcRenderer } from "electron";

const api = {
  platform: process.platform,
    getAppMetadata: () => ipcRenderer.invoke("peonyai:app-metadata"),
    getHostConnection: () => ipcRenderer.invoke("peonyai:host-connection"),
    getHostLifecycle: () => ipcRenderer.invoke("peonyai:host-lifecycle"),
    retryHost: () => ipcRenderer.invoke("peonyai:host-retry"),
    selectDirectory: (defaultPath?: string) => ipcRenderer.invoke("peonyai:select-directory", defaultPath),
  selectPath: (options?: {
    mode?: "file" | "directory" | "any";
    defaultPath?: string;
    title?: string;
  }) =>
        ipcRenderer.invoke("peonyai:select-path", options),
    openTaskArtifact: (taskId: string, artifactId: string): Promise<boolean> =>
      ipcRenderer.invoke("peonyai:open-task-artifact", taskId, artifactId),
    openExternal: (url: string) => ipcRenderer.invoke("peonyai:open-external", url),
  isSecureStorageAvailable: () =>
    ipcRenderer.invoke("peonyai:secret-available"),
    saveSecret: (key: string, value: string) => ipcRenderer.invoke("peonyai:secret-save", key, value),
    loadAllSecrets: () => ipcRenderer.invoke("peonyai:secret-load-all"),
    deleteSecret: (key: string) => ipcRenderer.invoke("peonyai:secret-delete", key),
};

contextBridge.exposeInMainWorld("peonyai", api);
