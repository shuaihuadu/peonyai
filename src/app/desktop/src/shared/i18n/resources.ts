export type AppLocale = "zh-CN" | "en-US";

type ConnectionTestMessages = { fallback: string } & Record<string, string>;

export interface UiDictionary {
    rail: {
        home: string;
        skills: string;
        schedules: string;
        settings: string;
        toggleTheme: string;
        toggleLanguage: string;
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
    markdown: {
        copy: string;
        copied: string;
        copyFailed: string;
        expand: string;
        collapse: string;
    };
    connection: {
        title: string;
        checking: string;
        starting: string;
        online: string;
        failed: string;
        offline: string;
        browser: string;
        retry: string;
        check: string;
        checkInProgress: string;
        diagnostics: string;
        closeNotice: string;
        issues: Record<"missingFiles" | "migration" | "hostStartup" | "hostExited" | "unreachable", string>;
    };
    home: {
        title: string;
        newTask: string;
        tasksLoading: string;
        tasksUnavailable: string;
        taskPagination: string;
        previousTaskPage: string;
        nextTaskPage: string;
        taskPageLabel: (pageNumber: number, totalPages: number) => string;
        selectFolder: string;
        noFolder: string;
        agentNeedsFolder: string;
        workspaceAppliesNext: string;
        workspaceSessionRestarted: string;
        taskActions: string;
        renameTask: string;
        taskName: string;
        pinTask: string;
        unpinTask: string;
        deleteTask: string;
        deleteTaskDescription: string;
        deleteTaskBusy: string;
        taskActionFailed: string;
        addFolder: string;
        attachFile: string;
        drawerLabel: string;
        tabArtifacts: string;
        tabChanges: string;
        placeholder: string;
        welcomePrefix: string;
        welcomeSuffix: string;
        today: string;
        earlier: string;
        emptyTasks: string;
        emptyArtifacts: string;
        previewArtifact: string;
        openArtifact: string;
        artifactUnavailable: string;
        artifactNoPreview: string;
        artifactLoading: string;
        emptyChanges: string;
        restoreBannerTitle: string;
        restoreBannerDesc: string;
        regenerate: string;
        copyResponse: string;
        responseCopied: string;
        likeResponse: string;
        dislikeResponse: string;
        regenerateTextOnly: string;
        alternateReply: string;
        regeneratingReply: string;
        taskStarting: string;
        taskExecuting: string;
        toolStatus: Record<"pending" | "in_progress" | "completed" | "failed", string>;
        runTodos: string;
        clearRunTodos: string;
        runSummary: { completed: string; duration: string; model: string; tokens: string; unavailable: string };
        taskAwaitingApproval: string;
        stoppingTask: string;
        stopTaskFailed: string;
        replyRegenerationFailed: string;
        replyRegenerationInterrupted: string;
        replyRegenerationCancelled: string;
        modes: {
            PlanOnly: { label: string; desc: string };
            AskBeforeEdit: { label: string; desc: string };
            AutoHandle: { label: string; desc: string };
        };
    };
    skills: {
        title: string;
        navSkills: string;
        navPaths: string;
        navTools: string;
        navMcp: string;
        navConnectors: string;
        mcpDiscoveredTools: string;
        mcpNoTools: string;
        mcpConnected: string;
        mcpConnectionFailed: string;
        mcpFailureDetails: ConnectionTestMessages;
        mcpTesting: string;
    };
    schedules: {
        title: string;
        navAll: string;
        navActive: string;
        navPaused: string;
        navHistory: string;
        addSchedule: string;
        editSchedule: string;
        createTitle: string;
        editTitle: string;
        runNow: string;
        paused: string;
        emptyActiveRuns: string;
        runListLoading: string;
        runListFailed: string;
        runCancelled: string;
        openRunTask: string;
        missingRunTask: string;
        trigger: {
            repeatLabel: string;
            weekdaysLabel: string;
            monthDayLabel: string;
            timeLabel: string;
            timeRequired: string;
            dateLabel: string;
            dateRequired: string;
            weekdaysRequired: string;
            startDateLabel: string;
            startTimeLabel: string;
            intervalLabel: string;
            unitLabel: string;
            minutes: string;
            hours: string;
            days: string;
            intervalRequired: string;
            invalidStart: string;
            types: Record<"Once" | "Daily" | "Weekly" | "Monthly" | "Interval", string>;
            weekdays: Record<"Monday" | "Tuesday" | "Wednesday" | "Thursday" | "Friday" | "Saturday" | "Sunday", string>;
            monthDay: (day: number) => string;
            everyMinutes: (minutes: number) => string;
            everyHours: (hours: number) => string;
            everyDays: (days: number) => string;
        };
        timeZoneLabel: string;
        systemTimeZone: string;
    };
    settings: {
        title: string;
        navProfile: string;
        navAgents: string;
        navModels: string;
        navSafety: string;
        defaultWorkspaceUnset: string;
        agentSaved: string;
    };
    models: {
        add: string;
        edit: string;
        name: string;
        protocol: string;
        serviceType: string;
        noAuthentication: string;
        compatible: string;
        model: string;
        deployment: string;
        endpoint: string;
        optionalEndpoint: string;
        authentication: string;
        tenant: string;
        optionalTenant: string;
        optionalSubscription: string;
        client: string;
        apiKey: string;
        clientSecret: string;
        azureCli: string;
        defaultAzureCredential: string;
        clientSecretAuth: string;
        empty: string;
        required: string;
        secretRequired: string;
        secureStorageRequired: string;
        saved: string;
        removed: string;
        testSuccess: string;
        testFailure: string;
        testFailureDetails: ConnectionTestMessages;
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
            toggleLanguage: "切换为英语",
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
        markdown: {
            copy: "复制代码",
            copied: "代码已复制",
            copyFailed: "复制失败",
            expand: "展开代码",
            collapse: "收起代码",
        },
        connection: {
            title: "后端服务",
            checking: "正在检测后端服务…",
            starting: "正在启动后端服务…",
            online: "后端服务已连接",
            failed: "后端服务启动失败",
            offline: "后端服务连接已断开",
            browser: "请在 Peony AI 桌面应用中打开。",
            retry: "重试",
            check: "检测连接",
            checkInProgress: "检测中…",
            diagnostics: "查看诊断",
            closeNotice: "关闭提示",
            issues: {
                missingFiles: "缺少后端服务文件，请重新安装 Peony AI。",
                migration: "无法准备本地数据库，后台尚未启动。",
                hostStartup: "后端服务未能在规定时间内启动，或子进程提前退出。",
                hostExited: "后端服务已退出。",
                unreachable: "未能连接到后端服务。",
            },
        },
        home: {
            title: "任务",
            newTask: "新建任务",
            tasksLoading: "正在加载任务…",
            tasksUnavailable: "无法加载任务列表。",
            taskPagination: "任务分页",
            previousTaskPage: "上一页",
            nextTaskPage: "下一页",
            taskPageLabel: (pageNumber, totalPages) => `第 ${pageNumber} / ${totalPages} 页`,
            selectFolder: "选择文件夹",
            noFolder: "不使用文件夹",
            agentNeedsFolder: "请先为这个智能体选择文件夹。",
            workspaceAppliesNext: "目录选择从下一条消息起生效。",
            workspaceSessionRestarted: "已用之前的聊天文字接上。旧目录的附件、权限和工具状态未带入。",
            taskActions: "对话操作",
            renameTask: "重命名对话",
            taskName: "对话名称",
            pinTask: "置顶",
            unpinTask: "取消置顶",
            deleteTask: "删除对话",
            deleteTaskDescription: "删除后无法撤销，也不能再从此对话预览成果或恢复文件改动。工作目录中的文件不会被删除。",
            deleteTaskBusy: "请先停止对话，再删除。",
            taskActionFailed: "操作未保存，请重试。",
            addFolder: "添加本地文件夹",
            attachFile: "引用文件",
            drawerLabel: "成果与文件",
            tabArtifacts: "成果预览",
            tabChanges: "文件改动",
            placeholder: "告诉 Peony 你想完成什么……",
            welcomePrefix: "你好，",
            welcomeSuffix: "今天想完成什么？",
            today: "今天",
            earlier: "更早",
            emptyTasks: "还没有任务，点击上方「新建任务」开始。",
            emptyArtifacts: "任务中产生的文档或表格会在这里展示。",
            previewArtifact: "预览",
            openArtifact: "用默认应用打开",
            artifactUnavailable: "无法读取或打开此成果。",
            artifactNoPreview: "此文件不支持应用内预览。",
            artifactLoading: "正在加载成果…",
            emptyChanges: "本次任务尚未改动文件夹中的文件。",
            restoreBannerTitle: "修改前已自动留存备份",
            restoreBannerDesc: "不满意可随时恢复原文件",
            regenerate: "重新生成",
            copyResponse: "复制回复",
            responseCopied: "回复已复制",
            likeResponse: "赞",
            dislikeResponse: "踩",
            regenerateTextOnly: "重新生成文本，不执行工具",
            alternateReply: "备选回复",
            regeneratingReply: "正在生成回复…",
            taskStarting: "正在准备执行…",
            taskExecuting: "Agent 正在执行",
            toolStatus: { pending: "待执行", in_progress: "执行中", completed: "已完成", failed: "执行失败" },
            runTodos: "Agent 待办",
            clearRunTodos: "清除待办显示",
            runSummary: { completed: "完成时间", duration: "耗时", model: "模型", tokens: "Token 用量", unavailable: "未提供" },
            taskAwaitingApproval: "等待确认",
            stoppingTask: "正在停止…",
            stopTaskFailed: "未能停止执行，请稍后重试。",
            replyRegenerationFailed: "未能生成备选回复，请重试。",
            replyRegenerationInterrupted: "回复生成已中断，请重试。",
            replyRegenerationCancelled: "已取消生成备选回复。",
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
        },
        skills: {
            title: "技能和工具",
            navSkills: "技能列表",
            navPaths: "技能目录",
            navTools: "常用工具",
            navMcp: "MCP 服务",
            mcpDiscoveredTools: "已发现工具",
            mcpNoTools: "未发现工具。",
            mcpConnected: "连接成功",
            mcpConnectionFailed: "连接失败。",
            mcpFailureDetails: {
                fallback: "无法连接 MCP 服务或读取工具列表。请检查服务设置后重试。",
                "mcp.connection_timeout": "连接测试超时。请确认服务已启动且可以访问。",
            },
            mcpTesting: "正在测试…",
            navConnectors: "外部连接",
        },
        schedules: {
            title: "定时任务",
            navAll: "全部计划",
            navActive: "运行中",
            navPaused: "已暂停",
            navHistory: "执行记录",
            addSchedule: "+ 添加定时任务",
            editSchedule: "编辑",
            createTitle: "新建定时任务",
            editTitle: "编辑定时任务",
            runNow: "立即运行",
            paused: "已暂停",
            emptyActiveRuns: "没有正在执行的定时任务。",
            runListLoading: "正在加载执行记录…",
            runListFailed: "无法加载执行记录。",
            runCancelled: "已取消",
            openRunTask: "查看任务",
            missingRunTask: "关联的任务已不可用。",
            trigger: {
                repeatLabel: "重复方式",
                weekdaysLabel: "执行星期",
                monthDayLabel: "每月日期",
                timeLabel: "执行时间",
                timeRequired: "请选择执行时间。",
                dateLabel: "执行日期",
                dateRequired: "请选择日期。",
                weekdaysRequired: "请至少选择一个星期。",
                startDateLabel: "起算日期",
                startTimeLabel: "起算时间",
                intervalLabel: "间隔",
                unitLabel: "间隔单位",
                minutes: "分钟",
                hours: "小时",
                days: "天",
                intervalRequired: "请输入有效的正整数间隔。",
                invalidStart: "所选时区在该日期没有这个时间，请重新选择。",
                types: { Once: "仅一次", Daily: "每天", Weekly: "每周", Monthly: "每月", Interval: "按间隔" },
                weekdays: { Monday: "星期一", Tuesday: "星期二", Wednesday: "星期三", Thursday: "星期四", Friday: "星期五", Saturday: "星期六", Sunday: "星期日" },
                monthDay: (day) => `${day} 日`,
                everyMinutes: (minutes) => `每 ${minutes} 分钟`,
                everyHours: (hours) => `每 ${hours} 小时`,
                everyDays: (days) => `每 ${days} 天`,
            },
            timeZoneLabel: "执行时区",
            systemTimeZone: "当前系统时区",
        },
        settings: {
            title: "设置",
            navProfile: "个人设置",
            navAgents: "智能体",
            navModels: "模型与密钥",
            navSafety: "文件安全",
            defaultWorkspaceUnset: "尚未设置默认工作区",
            agentSaved: "已保存智能体",
        },
        models: {
            add: "添加模型提供方",
            edit: "编辑模型提供方",
            name: "名称",
            protocol: "API 格式",
            serviceType: "服务类型",
            noAuthentication: "无需认证",
            compatible: "自定义服务",
            model: "默认模型名称",
            deployment: "部署名称",
            endpoint: "资源端点",
            optionalEndpoint: "服务端点（可选）",
            authentication: "认证方式",
            tenant: "租户 ID",
            optionalTenant: "租户 ID（可选）",
            optionalSubscription: "订阅 ID（可选）",
            client: "客户端 ID",
            apiKey: "API Key",
            clientSecret: "客户端密钥值",
            azureCli: "Azure CLI",
            defaultAzureCredential: "Azure 默认凭据",
            clientSecretAuth: "Entra ID（客户端密钥）",
            empty: "尚未配置模型提供方",
            required: "请填写名称与模型或部署名称",
            secretRequired: "请填写当前认证方式所需的密钥",
            secureStorageRequired: "操作系统安全存储不可用，未保存密钥",
            saved: "已保存模型提供方",
            removed: "已移除模型提供方",
            testSuccess: "连接成功",
            testFailure: "连接失败",
            testFailureDetails: {
                fallback: "请检查服务地址、模型和认证设置。",
                "model.connection_cli_unavailable": "未找到 Azure CLI 凭据。请运行 az login 登录。",
                "model.connection_default_azure_credential_unavailable": "未找到可用的 Azure 默认凭据。请配置 Azure 身份，或选择其他认证方式。",
                "model.connection_identity_failed": "身份验证失败。请检查配置的身份和权限。",
                "model.connection_unauthorized": "身份验证被拒绝。请检查配置的凭据。",
                "model.connection_forbidden": "访问被拒绝。请检查权限和网络访问限制。",
                "model.connection_not_found": "找不到服务端点或模型部署。",
                "model.connection_settings_missing": "缺少必填的模型设置或凭据。",
            },
        },
    },
    "en-US": {
        rail: {
            home: "Home",
            skills: "Skills & Tools",
            schedules: "Scheduled Tasks",
            settings: "Settings",
            toggleTheme: "Toggle theme",
            toggleLanguage: "Switch to Simplified Chinese",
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
        markdown: {
            copy: "Copy code",
            copied: "Code copied",
            copyFailed: "Copy failed",
            expand: "Expand code",
            collapse: "Collapse code",
        },
        connection: {
            title: "Backend service",
            checking: "Checking the backend service...",
            starting: "Starting the backend service...",
            online: "Backend service connected",
            failed: "The backend service failed to start",
            offline: "The backend service is disconnected",
            browser: "Open this in the Peony AI desktop app.",
            retry: "Retry",
            check: "Check connection",
            checkInProgress: "Checking...",
            diagnostics: "View diagnostics",
            closeNotice: "Dismiss notice",
            issues: {
                missingFiles: "Backend service files are missing. Reinstall Peony AI.",
                migration: "The local database could not be prepared. The service did not start.",
                hostStartup: "The backend service timed out during startup or exited early.",
                hostExited: "The backend service exited.",
                unreachable: "The backend service could not be reached.",
            },
        },
        home: {
            title: "Tasks",
            newTask: "New task",
            tasksLoading: "Loading tasks…",
            tasksUnavailable: "Could not load tasks.",
            taskPagination: "Task pagination",
            previousTaskPage: "Previous page",
            nextTaskPage: "Next page",
            taskPageLabel: (pageNumber, totalPages) => `Page ${pageNumber} of ${totalPages}`,
            selectFolder: "Select folder",
            noFolder: "No folder",
            agentNeedsFolder: "Choose a folder for this agent first.",
            workspaceAppliesNext: "The folder selection applies to your next message.",
            workspaceSessionRestarted: "Continued from the chat history. Attachments, permissions, and tool state from the previous folder were not carried over.",
            taskActions: "Conversation actions",
            renameTask: "Rename conversation",
            taskName: "Conversation name",
            pinTask: "Pin",
            unpinTask: "Unpin",
            deleteTask: "Delete conversation",
            deleteTaskDescription: "This cannot be undone. You will no longer be able to preview results or restore changes from this conversation. Files in your working folder will not be deleted.",
            deleteTaskBusy: "Stop the conversation before deleting it.",
            taskActionFailed: "The change was not saved. Try again.",
            addFolder: "Add local folder",
            attachFile: "Attach",
            drawerLabel: "Results & Files",
            tabArtifacts: "Results",
            tabChanges: "Changes",
            previewArtifact: "Preview",
            openArtifact: "Open in default app",
            artifactUnavailable: "This result could not be read or opened.",
            artifactNoPreview: "This file cannot be previewed in the app.",
            artifactLoading: "Loading results…",
            placeholder: "Tell Peony what you'd like to get done...",
            welcomePrefix: "Hi, ",
            welcomeSuffix: "What would you like to get done?",
            today: "Today",
            earlier: "Earlier",
            emptyTasks: "No tasks yet. Click New task above to begin.",
            emptyArtifacts:
                "Documents and tables produced in this task will appear here.",
            emptyChanges: "No files in this folder have been modified yet.",
            restoreBannerTitle: "Original files backed up automatically",
            restoreBannerDesc: "Revert any change whenever you like",
            regenerate: "Regenerate",
            copyResponse: "Copy response",
            responseCopied: "Response copied",
            likeResponse: "Like",
            dislikeResponse: "Dislike",
            regenerateTextOnly: "Regenerate text without running tools",
            alternateReply: "Alternate reply",
            regeneratingReply: "Generating reply…",
            taskStarting: "Starting…",
            taskExecuting: "Agent is working",
            toolStatus: { pending: "Pending", in_progress: "Running", completed: "Completed", failed: "Failed" },
            runTodos: "Agent to-dos",
            clearRunTodos: "Clear visible to-dos",
            runSummary: { completed: "Completed", duration: "Duration", model: "Model", tokens: "Tokens", unavailable: "Not reported" },
            taskAwaitingApproval: "Waiting for approval",
            stoppingTask: "Stopping…",
            stopTaskFailed: "Could not stop the run. Please try again.",
            replyRegenerationFailed: "Could not generate an alternate reply. Try again.",
            replyRegenerationInterrupted: "Reply generation was interrupted. Try again.",
            replyRegenerationCancelled: "Alternate reply generation cancelled.",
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
        },
        skills: {
            title: "Skills & Tools",
            navSkills: "Skills",
            navPaths: "Skill Folders",
            navTools: "Built-in Tools",
            navMcp: "MCP Servers",
            mcpDiscoveredTools: "Discovered tools",
            mcpNoTools: "No tools found.",
            mcpConnected: "Connected",
            mcpConnectionFailed: "Connection failed.",
            mcpFailureDetails: {
                fallback: "Could not connect to the MCP service or list its tools. Check the service settings and try again.",
                "mcp.connection_timeout": "The connection test timed out. Check that the service is running and reachable.",
            },
            mcpTesting: "Testing…",
            navConnectors: "Connections",
        },
        schedules: {
            title: "Scheduled Tasks",
            navAll: "All Schedules",
            navActive: "Running",
            navPaused: "Paused",
            navHistory: "Run History",
            addSchedule: "+ Add schedule",
            editSchedule: "Edit",
            createTitle: "New schedule",
            editTitle: "Edit schedule",
            timeZoneLabel: "Time Zone",
            systemTimeZone: "System default",
            runNow: "Run now",
            paused: "Paused",
            emptyActiveRuns: "No scheduled tasks are running.",
            runListLoading: "Loading runs…",
            runListFailed: "Could not load runs.",
            runCancelled: "Cancelled",
            openRunTask: "View task",
            missingRunTask: "The linked task is no longer available.",
            trigger: {
                repeatLabel: "Repeat",
                weekdaysLabel: "Days of week",
                monthDayLabel: "Day of month",
                timeLabel: "Run time",
                timeRequired: "Choose a run time.",
                dateLabel: "Run date",
                dateRequired: "Choose a date.",
                weekdaysRequired: "Choose at least one day of the week.",
                startDateLabel: "Start date",
                startTimeLabel: "Start time",
                intervalLabel: "Interval",
                unitLabel: "Interval unit",
                minutes: "Minutes",
                hours: "Hours",
                days: "Days",
                intervalRequired: "Enter a valid positive whole number for the interval.",
                invalidStart: "This time does not exist on the selected date in this time zone. Choose another time.",
                types: { Once: "Once", Daily: "Daily", Weekly: "Weekly", Monthly: "Monthly", Interval: "At intervals" },
                weekdays: { Monday: "Monday", Tuesday: "Tuesday", Wednesday: "Wednesday", Thursday: "Thursday", Friday: "Friday", Saturday: "Saturday", Sunday: "Sunday" },
                monthDay: (day) => `Day ${day}`,
                everyMinutes: (minutes) => `Every ${minutes} ${minutes === 1 ? "minute" : "minutes"}`,
                everyHours: (hours) => `Every ${hours} ${hours === 1 ? "hour" : "hours"}`,
                everyDays: (days) => `Every ${days} ${days === 1 ? "day" : "days"}`,
            },
        },
        settings: {
            title: "Settings",
            navProfile: "Personal Settings",
            navAgents: "Agents",
            navModels: "Models & Keys",
            navSafety: "File Safety",
            defaultWorkspaceUnset: "No default workspace set",
            agentSaved: "Agent saved",
        },
        models: {
            add: "Add model provider",
            edit: "Edit model provider",
            name: "Name",
            protocol: "API format",
            serviceType: "Service type",
            noAuthentication: "No authentication",
            compatible: "Custom service",
            model: "Default model name",
            deployment: "Deployment name",
            endpoint: "Resource endpoint",
            optionalEndpoint: "Service endpoint (optional)",
            authentication: "Authentication",
            tenant: "Tenant ID",
            optionalTenant: "Tenant ID (optional)",
            optionalSubscription: "Subscription ID (optional)",
            client: "Client ID",
            apiKey: "API Key",
            clientSecret: "Client secret value",
            azureCli: "Azure CLI",
            defaultAzureCredential: "Azure default credential",
            clientSecretAuth: "Entra ID (client secret)",
            empty: "No model providers configured",
            required: "Enter a name and a model or deployment name",
            secretRequired:
                "Enter the secret required by this authentication method",
            secureStorageRequired:
                "Operating system secure storage is unavailable; the secret was not saved",
            saved: "Model provider saved",
            removed: "Model provider removed",
            testSuccess: "Connection succeeded",
            testFailure: "Connection failed",
            testFailureDetails: {
                fallback: "Check the endpoint, model, and authentication settings.",
                "model.connection_cli_unavailable": "Azure CLI credentials are unavailable. Sign in with az login.",
                "model.connection_default_azure_credential_unavailable": "No default Azure credential is available. Configure an Azure identity or choose another authentication method.",
                "model.connection_identity_failed": "Authentication failed. Check the configured identity and permissions.",
                "model.connection_unauthorized": "Authentication was rejected. Check the configured credentials.",
                "model.connection_forbidden": "Access was denied. Check permissions and network restrictions.",
                "model.connection_not_found": "Endpoint or model deployment was not found.",
                "model.connection_settings_missing": "A required model setting or credential is missing.",
            },
        },
    },
};

export function connectionTestFailureDetail(messages: ConnectionTestMessages, errorCode?: string): string {
    return errorCode && Object.hasOwn(messages, errorCode)
        ? (messages[errorCode] ?? messages.fallback)
        : messages.fallback;
}
