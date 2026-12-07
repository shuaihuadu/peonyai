export interface PeonyAIDesktopApi {
  platform: NodeJS.Platform
  getAppMetadata: () => Promise<{
    version: string
    buildNumber: string | null
    commit: string | null
  }>
  getHostConnection: () => Promise<{
    baseUrl: string
    token: string | null
  }>
  selectDirectory: () => Promise<string | null>
  openPath: (targetPath: string) => Promise<string>
  openExternal: (url: string) => Promise<void>
  saveSecret: (key: string, value: string) => Promise<boolean>
  loadAllSecrets: () => Promise<Record<string, string>>
  deleteSecret: (key: string) => Promise<boolean>
}

declare global {
  interface Window {
    peonyai?: PeonyAIDesktopApi
  }
}

export {}
