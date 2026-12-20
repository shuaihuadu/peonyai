export interface HostConnection {
  baseUrl: string;
  token: string | null;
}

export type HostLifecycle =
  | { state: "starting" | "ready" | "external" }
  | { state: "failed"; issue: "missingFiles" | "migration" | "hostStartup" }
  | { state: "offline"; issue: "hostExited" };

export interface PeonyAIDesktopApi {
  platform: NodeJS.Platform;
  getAppMetadata: () => Promise<{
    version: string;
    buildNumber: string | null;
    commit: string | null;
  }>;
  getHostConnection: () => Promise<HostConnection | null>;
  getHostLifecycle: () => Promise<HostLifecycle>;
  retryHost: () => Promise<void>;
  selectDirectory: (defaultPath?: string) => Promise<string | null>;
  selectPath: (options?: {
    mode?: "file" | "directory" | "any";
    defaultPath?: string;
    title?: string;
  }) => Promise<string | null>;
  openTaskArtifact: (taskId: string, artifactId: string) => Promise<boolean>;
  openExternal: (url: string) => Promise<void>;
  isSecureStorageAvailable: () => Promise<boolean>;
  saveSecret: (key: string, value: string) => Promise<boolean>;
  loadAllSecrets: () => Promise<Record<string, string>>;
  deleteSecret: (key: string) => Promise<boolean>;
}

declare global {
  interface Window {
    peonyai?: PeonyAIDesktopApi;
  }
}

export {};
