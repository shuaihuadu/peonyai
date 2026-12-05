import type { PeonyAIDesktopApi } from './shared/network/contracts'

declare global {
  interface Window {
    peonyai: PeonyAIDesktopApi
  }
}

export {}