import { create } from "zustand";
import type { AppLocale } from "../shared/i18n/resources";

export type PrimaryView = "home" | "skills" | "schedules" | "settings";
export type SkillsSection = "skills" | "paths" | "tools" | "mcp" | "connectors";
export type SchedulesSection = "all" | "active" | "paused" | "history";
export type SettingsSection = "profile" | "agents" | "models" | "safety";
export type DrawerTab = "artifacts" | "changes";

interface AppState {
  locale: AppLocale;
  theme: "light" | "dark";
  activeView: PrimaryView;
  skillsSection: SkillsSection;
  schedulesSection: SchedulesSection;
  settingsSection: SettingsSection;
  taskSidebarCollapsed: boolean;
  drawerOpen: boolean;
  drawerTab: DrawerTab;
  selectedTaskId: string | null;
  toastMessage: string | null;

  setLocale: (locale: AppLocale) => void;
  toggleLocale: () => void;
  toggleTheme: () => void;
  setActiveView: (view: PrimaryView) => void;
  setSkillsSection: (section: SkillsSection) => void;
  setSchedulesSection: (section: SchedulesSection) => void;
  setSettingsSection: (section: SettingsSection) => void;
  setTaskSidebarCollapsed: (collapsed: boolean) => void;
  setDrawerOpen: (open: boolean) => void;
  setDrawerTab: (tab: DrawerTab) => void;
  setSelectedTaskId: (taskId: string | null) => void;
  showToast: (message: string) => void;
}

let toastTimer: ReturnType<typeof setTimeout> | null = null;

export const useAppStore = create<AppState>((set, get) => ({
  locale: "zh-CN",
  theme: "light",
  activeView: "home",
  skillsSection: "skills",
  schedulesSection: "all",
  settingsSection: "profile",
  taskSidebarCollapsed: false,
  drawerOpen: false,
  drawerTab: "artifacts",
  selectedTaskId: null,
  toastMessage: null,

  setLocale: (locale) => {
    if (typeof document !== "undefined") document.documentElement.lang = locale;
    set({ locale });
  },
  toggleLocale: () => get().setLocale(get().locale === "zh-CN" ? "en-US" : "zh-CN"),
  toggleTheme: () => {
    const next = get().theme === "light" ? "dark" : "light";
    document.documentElement.setAttribute("data-theme", next);
    set({ theme: next });
  },
  setActiveView: (activeView) => set({ activeView }),
  setSkillsSection: (skillsSection) => set({ skillsSection }),
  setSchedulesSection: (schedulesSection) => set({ schedulesSection }),
  setSettingsSection: (settingsSection) => set({ settingsSection }),
  setTaskSidebarCollapsed: (taskSidebarCollapsed) => set({ taskSidebarCollapsed }),
  setDrawerOpen: (drawerOpen) => set({ drawerOpen }),
  setDrawerTab: (drawerTab) => set({ drawerTab }),
  setSelectedTaskId: (selectedTaskId) => set({ selectedTaskId }),
  showToast: (message) => {
    set({ toastMessage: message });
    if (toastTimer) clearTimeout(toastTimer);
    toastTimer = setTimeout(() => set({ toastMessage: null }), 2600);
  },
}));
