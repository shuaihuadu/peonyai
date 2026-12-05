export interface PeonyAIDesktopApi {
  platform: NodeJS.Platform
  getAppMetadata: () => Promise<{
    version: string
    buildNumber: string | null
    commit: string | null
  }>
  selectDirectory: () => Promise<string | null>
  openExternal: (url: string) => Promise<void>
}

declare global {
  interface Window {
    peonyai: PeonyAIDesktopApi
  }
}

export {}
