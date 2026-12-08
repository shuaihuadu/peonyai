export type AppLocale = "zh-CN" | "en-US";

export interface UiDictionary {
    rail: {
        home: string;
        skills: string;
        schedules: string;
        settings: string;
        toggleTheme: string;
        profile: string;
    };
    common: {
        save: string;
        cancel: string;
        delete: string;
        remove: string;
        edit: string;
        add: string;
        enabled: string;
        disabled: string;
        connected: string;
        available: string;
        unavailable: string;
        test: string;
        rescan: string;
        restore: string;
        restoreAll: string;
        openInApp: string;
        send: string;
        stop: string;
    };
    home: {
        title: string;
        newTask: string;
        selectFolder: string;
        addFolder: string;
        attachFile: string;
        drawerLabel: string;
        tabArtifacts: string;
        tabChanges: string;
        placeholder: string;
        welcomePrefix: string;
        welcomeSuffix: string;
        welcomeSub: string;
        today: string;
        earlier: string;
        emptyTasks: string;
        emptyArtifacts: string;
        emptyChanges: string;
        restoreBannerTitle: string;
        restoreBannerDesc: string;
        hostOffline: string;
        modes: {
            PlanOnly: { label: string; desc: string };
            AskBeforeEdit: { label: string; desc: string };
            AutoHandle: { label: string; desc: string };
        };
        suggestions: Array<{ title: string; desc: string }>;
    };
    skills: {
        title: string;
        navSkills: string;
        navPaths: string;
        navTools: string;
        navMcp: string;
        navConnectors: string;
    };
    schedules: {
        title: string;
        navAll: string;
        navActive: string;
        navPaused: string;
        navHistory: string;
        addSchedule: string;
        runNow: string;
        paused: string;
    };
    settings: {
        title: string;
        navProfile: string;
        navAgents: string;
        navModels: string;
        navSafety: string;
        defaultWorkspaceUnset: string;
    };
}

export const resources: Record<AppLocale, UiDictionary> = {
    "zh-CN": {
        rail: {
            home: "主页",
            skills: "技能和工具",
            schedules: "定时任务",
            settings: "设置",
            toggleTheme: "切换深浅模式",
            profile: "个人设置",
        },
        common: {
            save: "保存",
            cancel: "取消",
            delete: "删除",
            remove: "移除",
            edit: "编辑",
            add: "添加",
            enabled: "已开启",
            disabled: "已停用",
            connected: "已连接",
            available: "可用",
            unavailable: "未安装",
            test: "测试连接",
            rescan: "重新扫描",
            restore: "恢复",
            restoreAll: "全部恢复原样",
            openInApp: "用默认应用打开",
            send: "发送",
            stop: "停止",
        },
        home: {
            title: "任务",
            newTask: "新建任务",
            selectFolder: "选择文件夹",
            addFolder: "添加本地文件夹",
            attachFile: "引用文件",
            drawerLabel: "成果与文件",
            tabArtifacts: "成果预览",
            tabChanges: "文件改动",
            placeholder: "告诉 Peony 你想完成什么……",
            welcomePrefix: "你好，",
            welcomeSuffix: "今天想完成什么？",
            welcomeSub:
                "选择下方常见任务，或先绑定一个本机文件夹后直接输入你的想法",
            today: "今天",
            earlier: "更早",
            emptyTasks: "还没有任务，点击上方「新建任务」开始。",
            emptyArtifacts: "任务中产生的文档或表格会在这里展示。",
            emptyChanges: "本次任务尚未改动文件夹中的文件。",
            restoreBannerTitle: "修改前已自动留存备份",
            restoreBannerDesc: "不满意可随时恢复原文件",
            hostOffline:
                "本地服务尚未启动，请先启动 Peony AI 本地服务或在设置中检查状态。",
            modes: {
                PlanOnly: {
                    label: "仅分析建议",
                    desc: "只查看文件与给出方案，不改动任何文件",
                },
                AskBeforeEdit: {
                    label: "修改前询问",
                    desc: "整理文件或运行脚本前先向你确认",
                },
                AutoHandle: {
                    label: "直接代办",
                    desc: "在当前文件夹内自动完成并保留撤销记录",
                },
            },
            suggestions: [
                {
                    title: "整理表格并写复盘",
                    desc: "汇总当前文件夹的销售或业务表格，提炼核心变化并生成复盘报告",
                },
                {
                    title: "起草一页纸摘要",
                    desc: "结合文件夹里的资料，提炼面向团队的核心结论与行动建议",
                },
                {
                    title: "资料调研与对比",
                    desc: "围绕当前主题整理结构化对比清单和可行建议",
                },
            ],
        },
        skills: {
            title: "技能和工具",
            navSkills: "技能列表",
            navPaths: "技能目录",
            navTools: "常用工具",
            navMcp: "MCP 服务",
            navConnectors: "外部连接",
        },
        schedules: {
            title: "定时任务",
            navAll: "全部计划",
            navActive: "运行中",
            navPaused: "已暂停",
            navHistory: "执行记录",
            addSchedule: "+ 添加定时任务",
            runNow: "立即运行",
            paused: "已暂停",
        },
        settings: {
            title: "设置",
            navProfile: "个人设置",
            navAgents: "智能体",
            navModels: "模型与密钥",
            navSafety: "文件安全",
            defaultWorkspaceUnset: "尚未设置默认工作区",
        },
    },
    "en-US": {
        rail: {
            home: "Home",
            skills: "Skills & Tools",
            schedules: "Scheduled Tasks",
            settings: "Settings",
            toggleTheme: "Toggle theme",
            profile: "Personal Settings",
        },
        common: {
            save: "Save",
            cancel: "Cancel",
            delete: "Delete",
            remove: "Remove",
            edit: "Edit",
            add: "Add",
            enabled: "Enabled",
            disabled: "Disabled",
            connected: "Connected",
            available: "Available",
            unavailable: "Not installed",
            test: "Test",
            rescan: "Rescan",
            restore: "Restore",
            restoreAll: "Restore all",
            openInApp: "Open in app",
            send: "Send",
            stop: "Stop",
        },
        home: {
            title: "Tasks",
            newTask: "New task",
            selectFolder: "Select folder",
            addFolder: "Add local folder",
            attachFile: "Attach",
            drawerLabel: "Results & Files",
            tabArtifacts: "Results",
            tabChanges: "Changes",
            placeholder: "Tell Peony what you'd like to get done...",
            welcomePrefix: "Hi, ",
            welcomeSuffix: "What would you like to get done?",
            welcomeSub:
                "Pick a starting point below or bind a folder and describe your task",
            today: "Today",
            earlier: "Earlier",
            emptyTasks: "No tasks yet. Click New task above to begin.",
            emptyArtifacts:
                "Documents and tables produced in this task will appear here.",
            emptyChanges: "No files in this folder have been modified yet.",
            restoreBannerTitle: "Original files backed up automatically",
            restoreBannerDesc: "Revert any change whenever you like",
            hostOffline:
                "Local host is not reachable yet. Start PeonyAI host to continue.",
            modes: {
                PlanOnly: {
                    label: "Advice only",
                    desc: "Read files and propose a plan without making edits",
                },
                AskBeforeEdit: {
                    label: "Ask before editing",
                    desc: "Confirm before changing files or running scripts",
                },
                AutoHandle: {
                    label: "Handle automatically",
                    desc: "Complete work inside this folder with undo support",
                },
            },
            suggestions: [
                {
                    title: "Analyze spreadsheets",
                    desc: "Combine data files in this folder into a clear summary report",
                },
                {
                    title: "Draft an executive brief",
                    desc: "Distill documents in this folder into a concise one-pager",
                },
                {
                    title: "Research & compare",
                    desc: "Organize key findings into a structured comparison checklist",
                },
            ],
        },
        skills: {
            title: "Skills & Tools",
            navSkills: "Skills",
            navPaths: "Skill Folders",
            navTools: "Built-in Tools",
            navMcp: "MCP Servers",
            navConnectors: "Connections",
        },
        schedules: {
            title: "Scheduled Tasks",
            navAll: "All Schedules",
            navActive: "Active",
            navPaused: "Paused",
            navHistory: "Run History",
            addSchedule: "+ Add schedule",
            runNow: "Run now",
            paused: "Paused",
        },
        settings: {
            title: "Settings",
            navProfile: "Personal Settings",
            navAgents: "Agents",
            navModels: "Models & Keys",
            navSafety: "File Safety",
            defaultWorkspaceUnset: "No default workspace set",
        },
    },
};
