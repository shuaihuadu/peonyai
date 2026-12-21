import { useEffect, useMemo, useRef, useState } from "react";
import { keepPreviousData, skipToken, useQuery, useQueryClient } from "@tanstack/react-query";
import { ChevronLeft, ChevronRight, Copy, Eye, ExternalLink, ThumbsDown, ThumbsUp, RotateCcw } from "lucide-react";
import { ResponseMarkdown } from "../components/response-markdown";
import { resources } from "../shared/i18n/resources";
import { viewCopy } from "../shared/i18n/view-copy";
import {
    hostClient,
    type ApprovalAction,
    type ExecutionMode,
    type StreamedTaskEvent,
} from "../shared/network/host-client";
import { useAppStore } from "../stores/app-store";

interface TimelineEntry {
    key: string;
    type: "step" | "text" | "approval" | "error";
    title?: string;
    body: string;
    detail?: string;
    approvalId?: string;
    singleUseApproval?: boolean;
    preview?: string;
    resolved?: boolean;
}

interface ConversationTurn {
    key: string;
    userMessage?: string;
    entries: TimelineEntry[];
    preparation?: string;
    completed: boolean;
}

const taskPageSize = 20;

const normalizeMode = (raw: ExecutionMode | number): ExecutionMode => {
    if (raw === 0 || raw === "PlanOnly") return "PlanOnly";
    if (raw === 2 || raw === "AutoHandle") return "AutoHandle";
    return "AskBeforeEdit";
};

export function HomeView() {
    const queryClient = useQueryClient();
    const {
        locale,
        taskSidebarCollapsed,
        setTaskSidebarCollapsed,
        drawerOpen,
        setDrawerOpen,
        drawerTab,
        setDrawerTab,
        selectedTaskId,
        setSelectedTaskId,
        setActiveView,
        setSettingsSection,
        showToast,
    } = useAppStore();

    const t = resources[locale];
    const copy = viewCopy[locale];
    const [taskPageNumber, setTaskPageNumber] = useState(1);
    const [draftFolderId, setDraftFolderId] = useState<string>("");
    const [draftAgentId, setDraftAgentId] = useState<string>("peony-agent");
    const [draftMode, setDraftMode] = useState<ExecutionMode>("AskBeforeEdit");
    const [prompt, setPrompt] = useState("");
    const [attachedFiles, setAttachedFiles] = useState<string[]>([]);
    const [previewSelection, setPreviewSelection] = useState<{ taskId: string; artifactId: string } | null>(null);
    const [openPopover, setOpenPopover] = useState<
        "folder" | "file" | "agent" | "mode" | null
    >(null);
    const [eventsByTask, setEventsByTask] = useState<
        Record<string, StreamedTaskEvent[]>
    >({});
    const scrollRef = useRef<HTMLDivElement | null>(null);
    const taskListRef = useRef<HTMLDivElement | null>(null);

    const foldersQuery = useQuery({
        queryKey: ["folders"],
        queryFn: hostClient.listFolders,
    });
    const workspaceQuery = useQuery({
        queryKey: ["workspace-settings"],
        queryFn: hostClient.getWorkspaceSettings,
    });
    const tasksQuery = useQuery({
        queryKey: ["tasks", "page", taskPageNumber],
        queryFn: () => hostClient.listTaskPage(taskPageNumber, taskPageSize),
        placeholderData: keepPreviousData,
        refetchInterval: 5000,
    });
    const activeTaskQuery = useQuery({
        queryKey: ["tasks", "detail", selectedTaskId],
        queryFn: selectedTaskId ? () => hostClient.getTask(selectedTaskId) : skipToken,
        initialData: () => tasksQuery.data?.items.find((task) => task.id === selectedTaskId),
        initialDataUpdatedAt: tasksQuery.dataUpdatedAt,
        refetchInterval: 5000,
    });
    const agentsQuery = useQuery({
        queryKey: ["agents"],
        queryFn: hostClient.listAgents,
    });
    const profilesQuery = useQuery({
        queryKey: ["profiles"],
        queryFn: hostClient.listProfiles,
    });

    const folders = foldersQuery.data ?? [];
    const taskPage = tasksQuery.data;
    const tasks = taskPage?.items ?? [];
    const activeTask = activeTaskQuery.data ?? null;

    const defaultFolderId = workspaceQuery.data?.defaultFolderId ?? "";
    const activeFolderId =
        activeTask?.folderId ??
        (draftFolderId || defaultFolderId || folders[0]?.id || "");
    const activeFolder = folders.find((f) => f.id === activeFolderId) ?? null;

    const filesQuery = useQuery({
        queryKey: ["folder-files", activeFolderId],
        queryFn: () => hostClient.listFolderFiles(activeFolderId),
        enabled: Boolean(activeFolderId),
    });

    const changesQuery = useQuery({
        queryKey: ["task-changes", activeTask?.id],
        queryFn: () => hostClient.listFileChanges(activeTask!.id),
        enabled: Boolean(activeTask?.id),
        refetchInterval: activeTask?.status === "running" ? 3000 : false,
    });

    const artifactQuery = useQuery({
        queryKey: ["task-artifacts", activeTask?.id],
        queryFn: () => hostClient.listTaskArtifacts(activeTask!.id),
        enabled: Boolean(activeTask?.id && drawerOpen && drawerTab === "artifacts"),
    });
    const selectedArtifactId = previewSelection?.taskId === activeTask?.id ? previewSelection?.artifactId : undefined;
    const previewQuery = useQuery({
        queryKey: ["task-artifact-preview", activeTask?.id, selectedArtifactId],
        queryFn: () => hostClient.getTaskArtifactContent(activeTask!.id, selectedArtifactId!, true),
        enabled: Boolean(activeTask?.id && selectedArtifactId && drawerOpen && drawerTab === "artifacts"),
        retry: false,
    });

    const activeProfile = useMemo(() => {
        const list = profilesQuery.data ?? [];
        return list.find((p) => p.isActive) ?? list[0] ?? null;
    }, [profilesQuery.data]);

    const allAgents = useMemo(() => {
        const adapters = (agentsQuery.data?.adapters ?? []).map((item) => ({
            id:
                item.descriptor.id === "peony"
                    ? "peony-agent"
                    : item.descriptor.id,
            name: item.descriptor.displayName,
            desc: item.availability.isAvailable
                ? item.descriptor.description
                : (item.availability.message ?? t.common.unavailable),
            available: item.availability.isAvailable,
            color: item.descriptor.accentColor,
        }));
        const userDefined = (agentsQuery.data?.userDefinedAgents ?? [])
            .filter(
                (item) => !adapters.some((adapter) => adapter.id === item.id),
            )
            .map((item) => ({
                id: item.id,
                name: item.name,
                desc: item.description,
                available: true,
                color: item.accentColor,
            }));
        return [...adapters, ...userDefined];
    }, [agentsQuery.data, t.common.unavailable]);

    const activeAgentId = activeTask?.agentId ?? draftAgentId;
    const activeAgent =
        allAgents.find((a) => a.id === activeAgentId) ?? allAgents[0];
    const activeMode: ExecutionMode = activeTask
        ? normalizeMode(activeTask.executionMode)
        : draftMode;

    useEffect(() => {
        if (!activeTask?.id) return;
        const controller = new AbortController();
        const taskId = activeTask.id;

        void hostClient
            .streamTaskEvents(
                taskId,
                0,
                (evt) => {
                    setEventsByTask((prev) => {
                        const current = prev[taskId] ?? [];
                        if (current.some((item) => item.seq === evt.seq))
                            return prev;
                        return { ...prev, [taskId]: [...current, evt] };
                    });
                    if (evt.eventType === "ArtifactProducedEvent") {
                        void queryClient.invalidateQueries({ queryKey: ["task-artifacts", taskId] });
                        void queryClient.invalidateQueries({ queryKey: ["task-artifact-preview", taskId] });
                    }
                    if (
                        evt.eventType === "RunCompletedEvent" ||
                        evt.eventType === "RunFailedEvent"
                    ) {
                        void queryClient.invalidateQueries({
                            queryKey: ["tasks"],
                        });
                        void queryClient.invalidateQueries({
                            queryKey: ["task-changes", taskId],
                        });
                    }
                },
                controller.signal,
            )
            .catch(() => {
                // Stream aborted on task switch or unmount.
            });

        return () => controller.abort();
    }, [activeTask?.id, queryClient]);

    useEffect(() => {
        const onKeyDown = (event: KeyboardEvent) => {
            if (
                (event.metaKey || event.ctrlKey) &&
                event.key.toLowerCase() === "n"
            ) {
                event.preventDefault();
                setSelectedTaskId(null);
                setDrawerOpen(false);
                setAttachedFiles([]);
            }
        };
        const onWindowClick = () => setOpenPopover(null);
        window.addEventListener("keydown", onKeyDown);
        window.addEventListener("click", onWindowClick);
        return () => {
            window.removeEventListener("keydown", onKeyDown);
            window.removeEventListener("click", onWindowClick);
        };
    }, [setDrawerOpen, setSelectedTaskId]);

    const turns = useMemo<ConversationTurn[]>(() => {
        if (!activeTask) return [];
        const raw = eventsByTask[activeTask.id] ?? [];
        const result: ConversationTurn[] = [];
        let turn: ConversationTurn = {
            key: "legacy",
            entries: [],
            completed: false,
        };
        result.push(turn);

        for (const evt of raw) {
            if (
                evt.eventType === "UserMessageEvent" ||
                (turn.completed &&
                    (evt.eventType === "TextDeltaEvent" ||
                        evt.eventType === "StepUpdatedEvent" ||
                        evt.eventType === "ApprovalRequiredEvent"))
            ) {
                turn.completed = true;
                turn = {
                    key: `turn-${evt.seq}`,
                    userMessage:
                        evt.eventType === "UserMessageEvent"
                            ? String(evt.payload.content ?? "")
                            : undefined,
                    entries: [],
                    completed: false,
                };
                result.push(turn);
            }
            const entries = turn.entries;
            if (evt.eventType === "TextDeltaEvent") {
                const delta = String(evt.payload.delta ?? "");
                const last = entries[entries.length - 1];
                if (last && last.type === "text") {
                    last.body += delta;
                } else {
                    entries.push({
                        key: `text-${evt.seq}`,
                        type: "text",
                        body: delta,
                    });
                }
            } else if (evt.eventType === "StepUpdatedEvent") {
                if (evt.payload.stepId === "peony-prepare") {
                    turn.preparation = String(evt.payload.summary ?? "");
                    continue;
                }
                entries.push({
                    key: `step-${evt.seq}`,
                    type: "step",
                    body: String(evt.payload.summary ?? ""),
                    detail: evt.payload.detail
                        ? String(evt.payload.detail)
                        : undefined,
                });
            } else if (evt.eventType === "ApprovalRequiredEvent") {
                entries.push({
                    key: `approval-${evt.seq}`,
                    type: "approval",
                    title: String(evt.payload.title ?? ""),
                    body: String(evt.payload.description ?? ""),
                    preview: String(evt.payload.preview ?? ""),
                    approvalId: String(evt.payload.approvalId ?? ""),
                    singleUseApproval: evt.payload.singleUse === true,
                });
            } else if (evt.eventType === "RunFailedEvent") {
                turn.completed = true;
                entries.push({
                    key: `err-${evt.seq}`,
                    type: "error",
                    title: String(evt.payload.errorCode ?? "Error"),
                    body: String(evt.payload.message ?? ""),
                });
            } else if (evt.eventType === "RunCompletedEvent") {
                turn.completed = true;
            }
        }
        return result.filter(
            (item) =>
                item.userMessage !== undefined ||
                item.entries.length > 0 ||
                item.preparation !== undefined,
        );
    }, [activeTask, eventsByTask]);

    useEffect(() => {
        if (scrollRef.current) {
            scrollRef.current.scrollTop = scrollRef.current.scrollHeight;
        }
    }, [turns]);

    const handleAddFolder = async () => {
        setOpenPopover(null);
        try {
            const selected = window.peonyai?.selectDirectory
                ? await window.peonyai.selectDirectory()
                : window.prompt(copy.common.folderPath);
            if (!selected) return;
            const saved = await hostClient.addFolder(selected);
            await queryClient.invalidateQueries({ queryKey: ["folders"] });
            setDraftFolderId(saved.id);
            setAttachedFiles([]);
            showToast(`${t.home.selectFolder}：${saved.name}`);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handleSend = async () => {
        const trimmed = prompt.trim();
        if (!trimmed || (selectedTaskId && !activeTask)) return;
        if (!activeFolderId) {
            showToast(t.home.selectFolder);
            return;
        }

        try {
            setPrompt("");
            if (!activeTask) {
                const created = await hostClient.createTask({
                    folderId: activeFolderId,
                    prompt: trimmed,
                    agentId: draftAgentId,
                    executionMode: draftMode,
                    contextFiles: attachedFiles,
                });
                setAttachedFiles([]);
                queryClient.setQueryData(["tasks", "detail", created.id], created);
                setTaskPageNumber(1);
                taskListRef.current?.scrollTo(0, 0);
                setSelectedTaskId(created.id);
                await queryClient.invalidateQueries({ queryKey: ["tasks"] });
            } else {
                await hostClient.sendTaskMessage(
                    activeTask.id,
                    trimmed,
                    attachedFiles,
                );
                setAttachedFiles([]);
                await queryClient.invalidateQueries({ queryKey: ["tasks"] });
            }
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handleCopyResponse = async (entries: TimelineEntry[]) => {
        try {
            const content = entries
                .filter((entry) => entry.type === "text")
                .map((entry) => entry.body)
                .join("\n\n");
            await navigator.clipboard.writeText(content);
            showToast(t.home.responseCopied);
        } catch {
            showToast(t.markdown.copyFailed);
        }
    };

    const handleApproval = async (
        approvalId: string,
        action: ApprovalAction,
    ) => {
        try {
            await hostClient.submitApproval(approvalId, action);
            showToast(action === "Deny" ? copy.home.denied : copy.home.approved);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handleRestore = async (changeId?: string) => {
        if (!activeTask) return;
        try {
            const res = await hostClient.restoreTaskChanges(
                activeTask.id,
                changeId,
            );
            await queryClient.invalidateQueries({
                queryKey: ["task-changes", activeTask.id],
            });
            showToast(copy.home.restoredCount(res.restored));
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const changes = changesQuery.data ?? [];
    const artifacts = artifactQuery.data ?? [];
    const preview = previewQuery.data;
    const activeChangesCount = changes.filter((c) => !c.restored).length;

    const homeClasses = [
        "home-view",
        taskSidebarCollapsed ? "task-sidebar-collapsed" : "",
        drawerOpen ? "" : "drawer-closed",
    ]
        .filter(Boolean)
        .join(" ");

    return (
        <div className={homeClasses}>
            <aside className="task-sidebar">
                <div className="sidebar-header">
                    <span className="sidebar-title">{t.home.title}</span>
                    <button
                        className="icon-btn"
                        type="button"
                        title={t.home.title}
                        onClick={() => setTaskSidebarCollapsed(true)}
                    >
                        <svg
                            width="16"
                            height="16"
                            viewBox="0 0 24 24"
                            fill="none"
                            stroke="currentColor"
                            strokeWidth="1.8"
                        >
                            <rect x="3" y="4" width="18" height="16" rx="3" />
                            <line x1="9" y1="4" x2="9" y2="20" />
                        </svg>
                    </button>
                </div>

                <div className="sidebar-primary-action">
                    <button
                        className="new-task-btn"
                        type="button"
                        onClick={() => {
                            setSelectedTaskId(null);
                            setDrawerOpen(false);
                            setAttachedFiles([]);
                        }}
                    >
                        <span className="new-task-left">
                            <svg
                                width="15"
                                height="15"
                                viewBox="0 0 24 24"
                                fill="none"
                                stroke="currentColor"
                                strokeWidth="2"
                            >
                                <path d="M12 5v14M5 12h14" />
                            </svg>
                            <span>{t.home.newTask}</span>
                        </span>
                    </button>
                </div>

                <div className="task-nav" ref={taskListRef} aria-busy={tasksQuery.isFetching && tasksQuery.isPlaceholderData}>
                    {tasks.length === 0 ? (
                        <div className="empty-drawer" role="status">
                            {tasksQuery.isPending
                                ? t.home.tasksLoading
                                : tasksQuery.isError
                                  ? t.home.tasksUnavailable
                                  : t.home.emptyTasks}
                        </div>
                    ) : (
                        <div className="task-group">
                            <div className="task-group-label">
                                {t.home.today}
                            </div>
                            {tasks.map((task) => {
                                const folder = folders.find(
                                    (f) => f.id === task.folderId,
                                );
                                const agent = allAgents.find(
                                    (a) => a.id === task.agentId,
                                );
                                return (
                                    <button
                                        key={task.id}
                                        className={`task-row ${activeTask?.id === task.id ? "active" : ""}`}
                                        type="button"
                                        onClick={() =>
                                            setSelectedTaskId(task.id)
                                        }
                                    >
                                        <div className="task-row-top">
                                            <span
                                                className={`dot dot-${task.status}`}
                                            />
                                            <span className="task-row-title">
                                                {task.title}
                                            </span>
                                        </div>
                                        <div className="task-row-sub">
                                            <span className="task-agent-tag">
                                                {agent?.name ?? task.agentId}
                                            </span>
                                            <span className="task-folder-name">
                                                {folder?.name ?? ""}
                                            </span>
                                        </div>
                                    </button>
                                );
                            })}
                        </div>
                    )}
                </div>
                {(taskPageNumber > 1 || (taskPage?.totalPages ?? 0) > 1) && (
                    <nav className="task-pagination" aria-label={t.home.taskPagination}>
                        <button
                            className="icon-btn"
                            type="button"
                            aria-label={t.home.previousTaskPage}
                            title={t.home.previousTaskPage}
                            disabled={taskPageNumber === 1 || tasksQuery.isPlaceholderData}
                            onClick={() => {
                                setTaskPageNumber(taskPageNumber - 1);
                                taskListRef.current?.scrollTo(0, 0);
                            }}
                        >
                            <ChevronLeft size={16} aria-hidden="true" />
                        </button>
                        <span aria-live="polite">
                            {taskPage && t.home.taskPageLabel(taskPage.pageNumber, taskPage.totalPages)}
                        </span>
                        <button
                            className="icon-btn"
                            type="button"
                            aria-label={t.home.nextTaskPage}
                            title={t.home.nextTaskPage}
                            disabled={taskPageNumber >= (taskPage?.totalPages ?? 0) || tasksQuery.isPlaceholderData}
                            onClick={() => {
                                setTaskPageNumber(taskPageNumber + 1);
                                taskListRef.current?.scrollTo(0, 0);
                            }}
                        >
                            <ChevronRight size={16} aria-hidden="true" />
                        </button>
                    </nav>
                )}
            </aside>

            <main className="stage">
                <header className="stage-header">
                    <div className="stage-header-left">
                        {taskSidebarCollapsed && (
                            <button
                                className="icon-btn"
                                type="button"
                                onClick={() => setTaskSidebarCollapsed(false)}
                            >
                                <svg
                                    width="16"
                                    height="16"
                                    viewBox="0 0 24 24"
                                    fill="none"
                                    stroke="currentColor"
                                    strokeWidth="1.8"
                                >
                                    <rect
                                        x="3"
                                        y="4"
                                        width="18"
                                        height="16"
                                        rx="3"
                                    />
                                    <line x1="9" y1="4" x2="9" y2="20" />
                                </svg>
                            </button>
                        )}
                        <div className="stage-title-group">
                            <h1 className="stage-title">
                                {activeTask ? activeTask.title : t.home.newTask}
                            </h1>
                            {activeFolder && (
                                <span className="stage-folder-pill">
                                    {activeFolder.name}
                                </span>
                            )}
                        </div>
                    </div>

                    <div className="row-actions">
                        {activeTask?.status === "running" && (
                            <button
                                className="btn-ghost-danger"
                                type="button"
                                onClick={() =>
                                    void hostClient.cancelTask(activeTask.id)
                                }
                            >
                                {t.common.stop}
                            </button>
                        )}
                        <button
                            className={`drawer-toggle-btn ${drawerOpen ? "active" : ""}`}
                            type="button"
                            onClick={() => setDrawerOpen(!drawerOpen)}
                        >
                            <span>{t.home.drawerLabel}</span>
                            {activeChangesCount > 0 && (
                                <span className="drawer-badge">
                                    {activeChangesCount}
                                </span>
                            )}
                        </button>
                    </div>
                </header>

                <div className="stage-scroll" ref={scrollRef}>
                    <div className="stage-inner">
                        {!activeTask ? (
                            <div className="welcome-view">
                                <h2 className="welcome-title">
                                    {t.home.welcomePrefix}
                                    {activeProfile?.name ?? "Peony"}，
                                    {t.home.welcomeSuffix}
                                </h2>
                                <p className="welcome-sub">
                                    {t.home.welcomeSub}
                                </p>
                                <div className="suggestion-grid">
                                    {t.home.suggestions.map((item) => (
                                        <button
                                            key={item.title}
                                            className="suggestion-card"
                                            type="button"
                                            onClick={() => setPrompt(item.desc)}
                                        >
                                            <strong>{item.title}</strong>
                                            <span>{item.desc}</span>
                                        </button>
                                    ))}
                                </div>
                            </div>
                        ) : (
                            <>
                                {turns.length === 0 && (
                                    <div className="msg-user">
                                        {activeTask.title}
                                    </div>
                                )}
                                {turns.map((turn, turnIndex) => {
                                    const timeline = turn.entries;
                                    return (
                                        <div
                                            key={turn.key}
                                            className="conversation-turn"
                                        >
                                            {(turn.userMessage !== undefined ||
                                                turnIndex === 0) && (
                                                <div className="msg-user">
                                                    {turn.userMessage === undefined ? (
                                                        activeTask.title
                                                    ) : (
                                                        <ResponseMarkdown content={turn.userMessage} />
                                                    )}
                                                </div>
                                            )}
                                            {timeline.map((entry, index) => {
                                                if (entry.type === "step") {
                                                    return (
                                                        <details
                                                            key={entry.key}
                                                            className="step-item"
                                                        >
                                                            <summary>
                                                                <span className="step-check">
                                                                    ✓
                                                                </span>
                                                                <span>
                                                                    {entry.body}
                                                                </span>
                                                            </summary>
                                                            {entry.detail && (
                                                                <div className="step-detail">
                                                                    {
                                                                        entry.detail
                                                                    }
                                                                </div>
                                                            )}
                                                        </details>
                                                    );
                                                }
                                                if (
                                                    entry.type === "approval" &&
                                                    entry.approvalId
                                                ) {
                                                    return (
                                                        <div
                                                            key={entry.key}
                                                            className="confirm-card"
                                                        >
                                                            <div className="confirm-title">
                                                                {entry.title}
                                                            </div>
                                                            <p className="confirm-desc">
                                                                {entry.body}
                                                            </p>
                                                            {entry.preview && (
                                                                <div className="confirm-preview">
                                                                    {
                                                                        entry.preview
                                                                    }
                                                                </div>
                                                            )}
                                                            <div className="confirm-actions">
                                                                <button
                                                                    className="btn-primary"
                                                                    type="button"
                                                                    onClick={() =>
                                                                        void handleApproval(
                                                                            entry.approvalId!,
                                                                            "AllowOnce",
                                                                        )
                                                                    }
                                                                >
                                                                    {copy.home.allowOnce}
                                                                </button>
                                                                {!entry.singleUseApproval && (
                                                                    <button
                                                                        className="btn-secondary"
                                                                        type="button"
                                                                        onClick={() =>
                                                                            void handleApproval(
                                                                                entry.approvalId!,
                                                                                "AllowSession",
                                                                            )
                                                                        }
                                                                    >
                                                                        {copy.home.allowSession}
                                                                    </button>
                                                                )}
                                                                <button
                                                                    className="btn-ghost-danger"
                                                                    type="button"
                                                                    onClick={() =>
                                                                        void handleApproval(
                                                                            entry.approvalId!,
                                                                            "Deny",
                                                                        )
                                                                    }
                                                                >
                                                                    {copy.home.deny}
                                                                </button>
                                                            </div>
                                                        </div>
                                                    );
                                                }
                                                if (entry.type === "error") {
                                                    return (
                                                        <div
                                                            key={entry.key}
                                                            className="confirm-card error-card"
                                                        >
                                                            <div className="confirm-title">
                                                                {entry.title}
                                                            </div>
                                                            <p className="confirm-desc">
                                                                {entry.body}
                                                            </p>
                                                        </div>
                                                    );
                                                }
                                                return (
                                                    <div
                                                        key={entry.key}
                                                        className="msg-assistant"
                                                    >
                                                        <div className="msg-assistant-body">
                                                            <ResponseMarkdown
                                                                content={
                                                                    entry.body
                                                                }
                                                                isStreaming={
                                                                    activeTask.status ===
                                                                        "running" &&
                                                                    !turn.completed &&
                                                                    turnIndex ===
                                                                        turns.length -
                                                                            1 &&
                                                                    index ===
                                                                        timeline.length -
                                                                            1
                                                                }
                                                            />
                                                        </div>
                                                    </div>
                                                );
                                            })}
                                            {(turn.preparation ||
                                                timeline.some(
                                                    (entry) =>
                                                        entry.type === "text",
                                                )) && (
                                                <div className="msg-response-toolbar">
                                                    {timeline.some(
                                                        (entry) =>
                                                            entry.type ===
                                                            "text",
                                                    ) && (
                                                        <div className="msg-response-actions">
                                                            <span
                                                                title={
                                                                    t.home
                                                                        .responseActionPending
                                                                }
                                                            >
                                                                <button
                                                                    type="button"
                                                                    aria-label={
                                                                        t.home
                                                                            .regenerate
                                                                    }
                                                                    disabled
                                                                >
                                                                    <RotateCcw
                                                                        size={
                                                                            16
                                                                        }
                                                                        aria-hidden="true"
                                                                    />
                                                                </button>
                                                            </span>
                                                            <button
                                                                type="button"
                                                                title={
                                                                    t.home
                                                                        .copyResponse
                                                                }
                                                                aria-label={
                                                                    t.home
                                                                        .copyResponse
                                                                }
                                                                onClick={() =>
                                                                    void handleCopyResponse(
                                                                        timeline,
                                                                    )
                                                                }
                                                            >
                                                                <Copy
                                                                    size={16}
                                                                    aria-hidden="true"
                                                                />
                                                            </button>
                                                            <span
                                                                title={
                                                                    t.home
                                                                        .responseActionPending
                                                                }
                                                            >
                                                                <button
                                                                    type="button"
                                                                    aria-label={
                                                                        t.home
                                                                            .likeResponse
                                                                    }
                                                                    disabled
                                                                >
                                                                    <ThumbsUp
                                                                        size={
                                                                            16
                                                                        }
                                                                        aria-hidden="true"
                                                                    />
                                                                </button>
                                                            </span>
                                                            <span
                                                                title={
                                                                    t.home
                                                                        .responseActionPending
                                                                }
                                                            >
                                                                <button
                                                                    type="button"
                                                                    aria-label={
                                                                        t.home
                                                                            .dislikeResponse
                                                                    }
                                                                    disabled
                                                                >
                                                                    <ThumbsDown
                                                                        size={
                                                                            16
                                                                        }
                                                                        aria-hidden="true"
                                                                    />
                                                                </button>
                                                            </span>
                                                        </div>
                                                    )}
                                                    {turn.preparation && (
                                                        <div
                                                            className="msg-response-footer"
                                                            role="status"
                                                        >
                                                            {turn.preparation}
                                                        </div>
                                                    )}
                                                </div>
                                            )}
                                        </div>
                                    );
                                })}
                            </>
                        )}
                    </div>
                </div>

                <div className="composer-area">
                    <div className="composer-box">
                        {attachedFiles.length > 0 && (
                            <div className="attached-files">
                                {attachedFiles.map((file) => (
                                    <span key={file} className="attached-chip">
                                        <span>{file}</span>
                                        <button
                                            type="button"
                                            onClick={() =>
                                                setAttachedFiles((prev) =>
                                                    prev.filter(
                                                        (f) => f !== file,
                                                    ),
                                                )
                                            }
                                        >
                                            ×
                                        </button>
                                    </span>
                                ))}
                            </div>
                        )}

                        <textarea
                            rows={2}
                            value={prompt}
                            placeholder={t.home.placeholder}
                            onChange={(e) => setPrompt(e.target.value)}
                            onKeyDown={(e) => {
                                if (
                                    e.key === "Enter" &&
                                    !e.shiftKey &&
                                    !e.nativeEvent.isComposing &&
                                    e.nativeEvent.keyCode !== 229
                                ) {
                                    e.preventDefault();
                                    void handleSend();
                                }
                            }}
                        />

                        <div className="composer-controls">
                            <div className="composer-left">
                                <div
                                    className="popover-anchor"
                                    onClick={(e) => e.stopPropagation()}
                                >
                                    <button
                                        className="pill-btn"
                                        type="button"
                                        onClick={() =>
                                            setOpenPopover(
                                                openPopover === "folder"
                                                    ? null
                                                    : "folder",
                                            )
                                        }
                                    >
                                        <span>
                                            {activeFolder?.name ??
                                                t.home.selectFolder}
                                        </span>
                                    </button>
                                    {openPopover === "folder" && (
                                        <div className="popover">
                                            {folders.map((folder) => (
                                                <button
                                                    key={folder.id}
                                                    className={`popover-item ${folder.id === activeFolderId ? "selected" : ""}`}
                                                    type="button"
                                                    onClick={() => {
                                                        setDraftFolderId(
                                                            folder.id,
                                                        );
                                                        setAttachedFiles([]);
                                                        setOpenPopover(null);
                                                    }}
                                                >
                                                    <span className="popover-item-title">
                                                        {folder.name}
                                                    </span>
                                                    <span className="popover-item-desc">
                                                        {folder.path}
                                                    </span>
                                                </button>
                                            ))}
                                            <div className="popover-divider" />
                                            <button
                                                className="popover-item"
                                                type="button"
                                                onClick={() =>
                                                    void handleAddFolder()
                                                }
                                            >
                                                <span className="popover-item-title">
                                                    + {t.home.addFolder}
                                                </span>
                                            </button>
                                        </div>
                                    )}
                                </div>

                                <div
                                    className="popover-anchor"
                                    onClick={(e) => e.stopPropagation()}
                                >
                                    <button
                                        className="pill-btn"
                                        type="button"
                                        onClick={() =>
                                            setOpenPopover(
                                                openPopover === "file"
                                                    ? null
                                                    : "file",
                                            )
                                        }
                                    >
                                        <span>{t.home.attachFile}</span>
                                    </button>
                                    {openPopover === "file" && (
                                        <div className="popover">
                                            {(filesQuery.data ?? []).length ===
                                            0 ? (
                                                <div
                                                    className="popover-item-desc"
                                                    style={{
                                                        padding: "8px 10px",
                                                    }}
                                                >
                                                    {activeFolder
                                                        ? copy.home.emptyFolder
                                                        : t.home.selectFolder}
                                                </div>
                                            ) : (
                                                (filesQuery.data ?? []).map(
                                                    (file) => (
                                                        <button
                                                            key={file}
                                                            className={`popover-item ${attachedFiles.includes(file) ? "selected" : ""}`}
                                                            type="button"
                                                            onClick={() => {
                                                                if (
                                                                    !attachedFiles.includes(
                                                                        file,
                                                                    )
                                                                ) {
                                                                    setAttachedFiles(
                                                                        (
                                                                            prev,
                                                                        ) => [
                                                                            ...prev,
                                                                            file,
                                                                        ],
                                                                    );
                                                                }
                                                                setOpenPopover(
                                                                    null,
                                                                );
                                                            }}
                                                        >
                                                            <span className="popover-item-title">
                                                                {file}
                                                            </span>
                                                        </button>
                                                    ),
                                                )
                                            )}
                                        </div>
                                    )}
                                </div>

                                <div
                                    className="popover-anchor"
                                    onClick={(e) => e.stopPropagation()}
                                >
                                    <button
                                        className="pill-btn"
                                        type="button"
                                        onClick={() =>
                                            setOpenPopover(
                                                openPopover === "agent"
                                                    ? null
                                                    : "agent",
                                            )
                                        }
                                    >
                                        <span
                                            className="agent-dot"
                                            style={{
                                                background: activeAgent?.color,
                                            }}
                                        />
                                        <span>
                                            {activeAgent?.name ?? "Peony"}
                                        </span>
                                    </button>
                                    {openPopover === "agent" && (
                                        <div className="popover">
                                            {allAgents.map((agent) => (
                                                <button
                                                    key={agent.id}
                                                    className={`popover-item ${agent.id === activeAgentId ? "selected" : ""}`}
                                                    type="button"
                                                    disabled={!agent.available}
                                                    onClick={() => {
                                                        setDraftAgentId(
                                                            agent.id,
                                                        );
                                                        setOpenPopover(null);
                                                    }}
                                                >
                                                    <span className="popover-item-title">
                                                        {agent.name}
                                                    </span>
                                                    <span className="popover-item-desc">
                                                        {agent.desc}
                                                    </span>
                                                </button>
                                            ))}
                                            <div className="popover-divider" />
                                            <button
                                                className="popover-item"
                                                type="button"
                                                onClick={() => {
                                                    setOpenPopover(null);
                                                    setActiveView("settings");
                                                    setSettingsSection(
                                                        "agents",
                                                    );
                                                }}
                                            >
                                                <span className="popover-item-title">
                                                    {copy.common.newAgent}
                                                </span>
                                            </button>
                                        </div>
                                    )}
                                </div>

                                <div
                                    className="popover-anchor"
                                    onClick={(e) => e.stopPropagation()}
                                >
                                    <button
                                        className="pill-btn"
                                        type="button"
                                        onClick={() =>
                                            setOpenPopover(
                                                openPopover === "mode"
                                                    ? null
                                                    : "mode",
                                            )
                                        }
                                    >
                                        <span>
                                            {t.home.modes[activeMode].label}
                                        </span>
                                    </button>
                                    {openPopover === "mode" && (
                                        <div className="popover">
                                            {(
                                                [
                                                    "PlanOnly",
                                                    "AskBeforeEdit",
                                                    "AutoHandle",
                                                ] as ExecutionMode[]
                                            ).map((mode) => (
                                                <button
                                                    key={mode}
                                                    className={`popover-item ${mode === activeMode ? "selected" : ""}`}
                                                    type="button"
                                                    onClick={() => {
                                                        setDraftMode(mode);
                                                        setOpenPopover(null);
                                                    }}
                                                >
                                                    <span className="popover-item-title">
                                                        {
                                                            t.home.modes[mode]
                                                                .label
                                                        }
                                                    </span>
                                                    <span className="popover-item-desc">
                                                        {
                                                            t.home.modes[mode]
                                                                .desc
                                                        }
                                                    </span>
                                                </button>
                                            ))}
                                        </div>
                                    )}
                                </div>
                            </div>

                            <button
                                className="send-btn"
                                type="button"
                                aria-label={t.common.send}
                                disabled={prompt.trim().length === 0 || Boolean(selectedTaskId && !activeTask)}
                                onClick={() => void handleSend()}
                            >
                                <svg
                                    width="15"
                                    height="15"
                                    viewBox="0 0 24 24"
                                    fill="none"
                                    stroke="currentColor"
                                    strokeWidth="2.2"
                                >
                                    <line x1="12" y1="19" x2="12" y2="5" />
                                    <polyline points="5 12 12 5 19 12" />
                                </svg>
                            </button>
                        </div>
                    </div>
                </div>
            </main>

            <aside className="drawer">
                <div className="drawer-header">
                    <div className="drawer-tabs">
                        <button
                            className={`drawer-tab ${drawerTab === "artifacts" ? "active" : ""}`}
                            type="button"
                            onClick={() => setDrawerTab("artifacts")}
                        >
                            {t.home.tabArtifacts}
                        </button>
                        <button
                            className={`drawer-tab ${drawerTab === "changes" ? "active" : ""}`}
                            type="button"
                            onClick={() => setDrawerTab("changes")}
                        >
                            {t.home.tabChanges}
                        </button>
                    </div>
                    <button
                        className="icon-btn"
                        type="button"
                        onClick={() => setDrawerOpen(false)}
                    >
                        ×
                    </button>
                </div>

                <div className="drawer-body">
                    {drawerTab === "artifacts" ? (
                        artifactQuery.isLoading || artifactQuery.isError || artifacts.length === 0 ? (
                            <div className="empty-drawer" role="status">
                                {artifactQuery.isLoading ? t.home.artifactLoading : artifactQuery.isError ? t.home.artifactUnavailable : t.home.emptyArtifacts}
                            </div>
                        ) : artifacts.map((artifact) => (
                            <section className="change-card" key={artifact.id}>
                                <div className="change-head">
                                    <span className="change-name" title={artifact.relativePath}>{artifact.label}</span>
                                    <div className="row-actions">
                                        <button className="btn-secondary" type="button" aria-pressed={selectedArtifactId === artifact.id}
                                            aria-label={`${t.home.previewArtifact}: ${artifact.label}`} title={t.home.previewArtifact}
                                            onClick={() => setPreviewSelection(selectedArtifactId === artifact.id ? null : { taskId: activeTask!.id, artifactId: artifact.id })}>
                                            <Eye size={16} />
                                        </button>
                                        <button className="btn-secondary" type="button" aria-label={`${t.home.openArtifact}: ${artifact.label}`} title={t.home.openArtifact}
                                            onClick={async () => {
                                                try {
                                                    if (!await window.peonyai?.openTaskArtifact(activeTask!.id, artifact.id)) showToast(t.home.artifactUnavailable);
                                                } catch {
                                                    showToast(t.home.artifactUnavailable);
                                                }
                                            }}>
                                            <ExternalLink size={16} />
                                        </button>
                                    </div>
                                </div>
                                {selectedArtifactId === artifact.id && (
                                    preview?.rows ? (
                                        <div className="response-markdown" style={{ overflow: "auto" }}>
                                            <table><tbody>{preview.rows.map((row, rowIndex) => (
                                                <tr key={rowIndex}>{row.map((cell, cellIndex) => rowIndex === 0
                                                    ? <th scope="col" key={cellIndex}>{cell}</th>
                                                    : <td key={cellIndex}>{cell}</td>)}</tr>
                                            ))}</tbody></table>
                                        </div>
                                    ) : preview?.text != null ? (
                                        /\.(md|markdown)$/i.test(artifact.relativePath)
                                            ? <ResponseMarkdown content={preview.text} localPreview />
                                            : <pre style={{ whiteSpace: "pre-wrap", overflowWrap: "anywhere" }}>{preview.text}</pre>
                                    ) : (
                                        <div role="status">{previewQuery.isLoading ? t.home.artifactLoading : previewQuery.isError ? t.home.artifactUnavailable : t.home.artifactNoPreview}</div>
                                    )
                                )}
                            </section>
                        ))
                    ) : changes.length === 0 ? (
                        <div className="empty-drawer">
                            {t.home.emptyChanges}
                        </div>
                    ) : (
                        <>
                            <div className="restore-banner">
                                <div>
                                    <strong>{t.home.restoreBannerTitle}</strong>
                                    <span>{t.home.restoreBannerDesc}</span>
                                </div>
                                <button
                                    className="btn-ghost-danger"
                                    type="button"
                                    disabled={activeChangesCount === 0}
                                    onClick={() => void handleRestore()}
                                >
                                    {t.common.restoreAll}
                                </button>
                            </div>
                            {changes.map((c) => {
                                const changeType = typeof c.changeType === "number"
                                    ? (["Added", "Modified", "Deleted"] as const)[c.changeType]
                                    : c.changeType;
                                return (
                                <div key={c.id} className="change-card">
                                    <div className="change-head">
                                        <span className="change-name">
                                            {c.relativePath}
                                        </span>
                                        <div className="row-actions">
                                            <span
                                                className={`badge ${c.restored ? "badge-restored" : "badge-modified"}`}
                                            >
                                                {c.restored
                                                    ? copy.home.restored
                                                    : copy.home.changes[changeType] ?? String(c.changeType)}
                                            </span>
                                            {!c.restored && (
                                                <button
                                                    className="btn-secondary"
                                                    type="button"
                                                    onClick={() =>
                                                        void handleRestore(c.id)
                                                    }
                                                >
                                                    {t.common.restore}
                                                </button>
                                            )}
                                        </div>
                                        {c.diffPreview && <p className="change-name">{c.diffPreview}</p>}
                                    </div>
                                </div>
                                );
                            })}
                        </>
                    )}
                </div>
            </aside>
        </div>
    );
}
