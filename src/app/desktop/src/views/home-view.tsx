import { useEffect, useMemo, useRef, useState } from "react";
import { keepPreviousData, skipToken, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowUp, ChevronLeft, ChevronRight, Eye, ExternalLink, Square } from "lucide-react";
import { ResponseMarkdown } from "../components/response-markdown";
import { Loading } from "../components/ui/loading";
import { resources } from "../shared/i18n/resources";
import { viewCopy } from "../shared/i18n/view-copy";
import {
    hostClient,
    HostRequestError,
    type ApprovalAction,
    type ExecutionMode,
    type ReplyFeedback,
    type StreamedTaskEvent,
} from "../shared/network/host-client";
import { useAppStore } from "../stores/app-store";
import { ReplyActions } from "./reply-actions";
import { readTaskConversation } from "./task-conversation";
import { LogoAnimation } from "./logo-animation";
import { TaskListRow } from "./task-list-row";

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
    const [draftFolderId, setDraftFolderId] = useState<string | null>(null);
    const [savingWorkspace, setSavingWorkspace] = useState(false);
    const [sending, setSending] = useState(false);
    const [draftAgentId, setDraftAgentId] = useState<string>("peony-agent");
    const [draftMode, setDraftMode] = useState<ExecutionMode>("AskBeforeEdit");
    const [prompt, setPrompt] = useState("");
    const [attachments, setAttachments] = useState<{ folderId: string; files: string[] } | null>(null);
    const [previewSelection, setPreviewSelection] = useState<{ taskId: string; artifactId: string } | null>(null);
    const [openPopover, setOpenPopover] = useState<
        "folder" | "file" | "agent" | "mode" | null
    >(null);
    const [eventsByTask, setEventsByTask] = useState<
        Record<string, StreamedTaskEvent[]>
    >({});
    const [launchingReply, setLaunchingReply] = useState<string>();
    const [pendingFeedback, setPendingFeedback] = useState<ReadonlySet<number>>(new Set());
    const scrollRef = useRef<HTMLDivElement | null>(null);
    const taskListRef = useRef<HTMLDivElement | null>(null);

    const foldersQuery = useQuery({
        queryKey: ["folders"],
        queryFn: hostClient.listFolders,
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
    const stopTask = useMutation({
        mutationFn: hostClient.cancelTask,
        onError: () => showToast(t.home.stopTaskFailed),
        onSettled: () => queryClient.invalidateQueries({ queryKey: ["tasks"] }),
    });

    const folders = foldersQuery.data ?? [];
    const taskPage = tasksQuery.data;
    const tasks = taskPage?.items ?? [];
    const activeTask = activeTaskQuery.data ?? null;

    const activeFolderId = selectedTaskId
        ? activeTask?.workspaceFolderId === undefined ? activeTask?.folderId ?? null : activeTask.workspaceFolderId
        : draftFolderId;
    const activeFolder = folders.find((f) => f.id === activeFolderId) ?? null;
    const attachedFiles = attachments?.folderId === activeFolderId ? attachments.files : [];
    const hasTaskWorkspace = Boolean(activeFolderId && activeTask) || Boolean(activeTask?.hasWorkspaceHistory ?? activeTask?.folderId);
    const drawerVisible = hasTaskWorkspace && drawerOpen;

    const filesQuery = useQuery({
        queryKey: ["folder-files", activeFolderId],
        queryFn: activeFolderId ? () => hostClient.listFolderFiles(activeFolderId) : skipToken,
    });

    const changesQuery = useQuery({
        queryKey: ["task-changes", activeTask?.id],
        queryFn: () => hostClient.listFileChanges(activeTask!.id),
        enabled: hasTaskWorkspace,
        refetchInterval: activeTask?.status === "running" ? 3000 : false,
    });

    const artifactQuery = useQuery({
        queryKey: ["task-artifacts", activeTask?.id],
        queryFn: () => hostClient.listTaskArtifacts(activeTask!.id),
        enabled: drawerVisible && drawerTab === "artifacts",
    });
    const selectedArtifactId = previewSelection?.taskId === activeTask?.id ? previewSelection?.artifactId : undefined;
    const previewQuery = useQuery({
        queryKey: ["task-artifact-preview", activeTask?.id, selectedArtifactId],
        queryFn: () => hostClient.getTaskArtifactContent(activeTask!.id, selectedArtifactId!, true),
        enabled: Boolean(selectedArtifactId && drawerVisible && drawerTab === "artifacts"),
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
        let lastSeq = 0;
        let retryTimer: ReturnType<typeof setTimeout> | undefined;

        const connect = () => void hostClient
            .streamTaskEvents(
                taskId,
                lastSeq,
                (evt) => {
                    if (controller.signal.aborted || evt.seq <= lastSeq) return;
                    lastSeq = evt.seq;
                    setEventsByTask((prev) => {
                        const current = prev[taskId] ?? [];
                        if (current.some((item) => item.seq === evt.seq))
                            return prev;
                        return { ...prev, [taskId]: [...current, evt] };
                    });
                    if (evt.eventType === "ReplyRegenerationStartedEvent") {
                        setLaunchingReply((current) => current === taskId ? undefined : current);
                    }
                    if (evt.eventType === "ReplyFeedbackChangedEvent" && typeof evt.payload.replySeq === "number") {
                        const replySeq = evt.payload.replySeq;
                        setPendingFeedback((current) => {
                            if (!current.has(replySeq)) return current;
                            const next = new Set(current);
                            next.delete(replySeq);
                            return next;
                        });
                    }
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
            .then(reconnect, reconnect);

        function reconnect() {
            if (!controller.signal.aborted) retryTimer = setTimeout(connect, 1000);
        }

        connect();
        return () => {
            controller.abort();
            clearTimeout(retryTimer);
        };
    }, [activeTask?.id, queryClient]);

    useEffect(() => {
        const onKeyDown = (event: KeyboardEvent) => {
            if (
                (event.metaKey || event.ctrlKey) &&
                event.key.toLowerCase() === "n"
            ) {
                event.preventDefault();
                setSelectedTaskId(null);
                setDraftFolderId(null);
                setDrawerOpen(false);
                setAttachments(null);
                setOpenPopover(null);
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

    const activeEvents = activeTask ? eventsByTask[activeTask.id] : undefined;
    const { turns, feedback, regenerating } = useMemo(() => readTaskConversation(activeEvents ?? []), [activeEvents]);
    const replyBusy = regenerating || (activeTask !== null && launchingReply === activeTask.id);
    const taskStatus = activeTask?.status;
    const latestTurn = turns.at(-1);
    const taskRunning = taskStatus === "running" || (latestTurn?.questionSeq !== undefined && !latestTurn.completed);
    const isExecuting = replyBusy || taskRunning || taskStatus === "approval" || taskStatus === "queued";
    const stopping = stopTask.isPending && stopTask.variables === activeTask?.id;
    const executionStatus = stopping ? t.home.stoppingTask
        : taskStatus === "approval" ? t.home.taskAwaitingApproval
        : replyBusy ? t.home.regeneratingReply
        : taskRunning ? t.home.taskExecuting
        : taskStatus === "queued" || sending ? t.home.taskStarting
        : "";
    const supportsRegeneration = activeAgentId === "peony" || activeAgentId === "peony-agent" ||
        (agentsQuery.data?.userDefinedAgents ?? []).some((agent) => agent.id === activeAgentId);
    const canChooseFolder = !selectedTaskId || Boolean(activeTask);
    const canClearFolder = !activeTask || supportsRegeneration;

    useEffect(() => {
        if (scrollRef.current) {
            scrollRef.current.scrollTop = scrollRef.current.scrollHeight;
        }
    }, [turns]);

    const handleChooseFolder = async (folderId: string | null) => {
        if (!canChooseFolder || savingWorkspace || useAppStore.getState().selectedTaskId !== selectedTaskId) return;
        if (folderId === null && !canClearFolder) return;
        setOpenPopover(null);
        if (folderId === activeFolderId) return;
        if (!activeTask) {
            setDraftFolderId(folderId);
            setAttachments(null);
            return;
        }

        setSavingWorkspace(true);
        const queryKey = ["tasks", "detail", activeTask.id];
        try {
            const updated = await hostClient.setTaskWorkspace(activeTask.id, folderId);
            await queryClient.cancelQueries({ queryKey });
            if (useAppStore.getState().selectedTaskId === activeTask.id) {
                setAttachments(null);
                showToast(t.home.workspaceAppliesNext);
            }
            queryClient.setQueryData(queryKey, updated);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        } finally {
            setSavingWorkspace(false);
        }
    };

    const handleAddFolder = async () => {
        setOpenPopover(null);
        try {
            const selected = window.peonyai?.selectDirectory
                ? await window.peonyai.selectDirectory()
                : window.prompt(copy.common.folderPath);
            if (!selected) return;
            const saved = await hostClient.addFolder(selected);
            await queryClient.invalidateQueries({ queryKey: ["folders"] });
            await handleChooseFolder(saved.id);
            if (!selectedTaskId) showToast(`${t.home.selectFolder}：${saved.name}`);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handleSend = async () => {
        const trimmed = prompt.trim();
        if (!trimmed || isExecuting || sending || savingWorkspace || (selectedTaskId && !activeTask)) return;
        if (!activeFolderId && !supportsRegeneration) {
            showToast(t.home.agentNeedsFolder);
            return;
        }

        setSending(true);
        try {
            if (!activeTask) {
                const created = await hostClient.createTask({
                    folderId: activeFolderId,
                    prompt: trimmed,
                    agentId: draftAgentId,
                    executionMode: activeFolderId ? draftMode : "PlanOnly",
                    contextFiles: activeFolderId ? attachedFiles : undefined,
                });
                setPrompt((current) => current === prompt ? "" : current);
                setAttachments((current) => current === attachments ? null : current);
                queryClient.setQueryData(["tasks", "detail", created.id], created);
                setTaskPageNumber(1);
                taskListRef.current?.scrollTo(0, 0);
                setSelectedTaskId(created.id);
                await queryClient.invalidateQueries({ queryKey: ["tasks"] });
            } else {
                await hostClient.sendTaskMessage(
                    activeTask.id,
                    trimmed,
                    activeFolderId,
                    activeFolderId ? attachedFiles : undefined,
                );
                if (useAppStore.getState().selectedTaskId === activeTask.id) {
                    setPrompt((current) => current === prompt ? "" : current);
                    setAttachments((current) => current === attachments ? null : current);
                }
                await queryClient.invalidateQueries({ queryKey: ["tasks"] });
            }
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
            if (activeTask && err instanceof HostRequestError && err.code === "task.workspace_changed") {
                setAttachments((current) => current === attachments ? null : current);
                await queryClient.invalidateQueries({ queryKey: ["tasks", "detail", activeTask.id] });
            }
        } finally {
            setSending(false);
        }
    };

    const handleCopyResponse = async (entries: ReadonlyArray<{ type: string; body: string }>) => {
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

    const handleRegenerate = async (replySeq: number) => {
        if (!activeTask || isExecuting || sending) return;
        setLaunchingReply(activeTask.id);
        try {
            await hostClient.regenerateTaskReply(activeTask.id, replySeq);
        } catch (error) {
            setLaunchingReply((current) => current === activeTask.id ? undefined : current);
            showToast(error instanceof Error ? error.message : String(error));
        }
    };

    const handleReplyFeedback = async (replySeq: number, value: ReplyFeedback) => {
        if (!activeTask || pendingFeedback.has(replySeq)) return;
        setPendingFeedback((current) => new Set(current).add(replySeq));
        try {
            await hostClient.setTaskReplyFeedback(activeTask.id, replySeq, value);
        } catch (error) {
            setPendingFeedback((current) => {
                const next = new Set(current);
                next.delete(replySeq);
                return next;
            });
            showToast(error instanceof Error ? error.message : String(error));
        }
    };

    const renderReplyActions = (reply: (typeof turns)[number]["alternatives"][number], canRegenerate = false) => {
        const replySeq = reply.replySeq;
        return <ReplyActions
            labels={t.home}
            feedback={replySeq !== undefined ? feedback.get(replySeq) ?? "none" : "none"}
            canGiveFeedback={replySeq !== undefined}
            canRegenerate={canRegenerate && replySeq !== undefined}
            pendingFeedback={replySeq !== undefined && pendingFeedback.has(replySeq)}
            onCopy={() => void handleCopyResponse(reply.entries)}
            onRegenerate={() => { if (replySeq !== undefined) void handleRegenerate(replySeq); }}
            onFeedback={(value) => { if (replySeq !== undefined) void handleReplyFeedback(replySeq, value); }}
        />;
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
        drawerVisible ? "" : "drawer-closed",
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
                            setDraftFolderId(null);
                            setDrawerOpen(false);
                            setAttachments(null);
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

                <div className="task-nav" ref={taskListRef} aria-busy={tasksQuery.isPending || tasksQuery.isFetching && tasksQuery.isPlaceholderData}>
                    {tasks.length === 0 ? (
                        tasksQuery.isPending ? <Loading label={t.home.tasksLoading} size="sm" layout="inline" /> : (
                            <div className="empty-drawer" role="status">
                                {tasksQuery.isError ? t.home.tasksUnavailable : t.home.emptyTasks}
                            </div>
                        )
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
                                    <TaskListRow
                                        key={task.id}
                                        task={task}
                                        active={activeTask?.id === task.id}
                                        agentName={agent?.name ?? task.agentId}
                                        folderName={folder?.name ?? ""}
                                        running={["running", "approval", "queued"].includes(task.status)}
                                        text={t}
                                        onSelect={() => {
                                            if (task.id !== selectedTaskId) setAttachments(null);
                                            setSelectedTaskId(task.id);
                                        }}
                                        onUpdated={async (action) => {
                                            if (action === "delete") {
                                                if (useAppStore.getState().selectedTaskId === task.id) {
                                                    setSelectedTaskId(null);
                                                    setDraftFolderId(null);
                                                    setPrompt("");
                                                    setAttachments(null);
                                                    setDrawerOpen(false);
                                                }
                                                queryClient.removeQueries({ queryKey: ["tasks", "detail", task.id] });
                                                setEventsByTask((current) => Object.fromEntries(Object.entries(current).filter(([id]) => id !== task.id)));
                                            }
                                            if (action === "pin") {
                                                setTaskPageNumber(1);
                                                taskListRef.current?.scrollTo(0, 0);
                                            }
                                            await queryClient.invalidateQueries({ queryKey: ["tasks"] });
                                            if (action === "delete") {
                                                setTaskPageNumber((current) => {
                                                    const page = queryClient.getQueryData<typeof taskPage>(["tasks", "page", current]);
                                                    return page ? Math.min(current, Math.max(1, page.totalPages)) : current;
                                                });
                                            }
                                        }}
                                    />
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
                        {hasTaskWorkspace && (
                            <button
                                className={`drawer-toggle-btn ${drawerVisible ? "active" : ""}`}
                                type="button"
                                onClick={() => setDrawerOpen(!drawerVisible)}
                            >
                                <span>{t.home.drawerLabel}</span>
                                {activeChangesCount > 0 && (
                                    <span className="drawer-badge">
                                        {activeChangesCount}
                                    </span>
                                )}
                            </button>
                        )}
                    </div>
                </header>

                <div className="stage-scroll" ref={scrollRef}>
                    <div className="stage-inner">
                        {!activeTask ? (
                            <div className="welcome-view">
                                <LogoAnimation />
                                <h2 className="welcome-title">
                                    {t.home.welcomePrefix}
                                    {activeProfile?.name ?? "Peony"}，
                                    {t.home.welcomeSuffix}
                                </h2>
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
                                            {turn.workspaceSessionRestarted && (
                                                <div className="msg-response-footer" role="status">{t.home.workspaceSessionRestarted}</div>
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
                                                                    taskRunning &&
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
                                                    {timeline.some((entry) => entry.type === "text") && renderReplyActions(turn,
                                                        supportsRegeneration && turn.questionSeq !== undefined && turnIndex === turns.length - 1 &&
                                                        !isExecuting && !sending)}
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
                                            {turn.alternatives.map((alternative) => (
                                                <section key={alternative.key} className="alternate-reply" aria-label={t.home.alternateReply}>
                                                    <div className="msg-response-footer">{t.home.alternateReply}</div>
                                                    {!alternative.completed && alternative.entries.length === 0 && (
                                                        <div className="msg-response-footer" role="status">{t.home.regeneratingReply}</div>
                                                    )}
                                                    {alternative.entries.map((entry) => entry.type === "error" ? (
                                                        <div key={entry.key} className="confirm-card error-card" role="status">
                                                            {entry.title === "cancelled" ? t.home.replyRegenerationCancelled
                                                                : entry.title === "dependency_interrupted" ? t.home.replyRegenerationInterrupted
                                                                : t.home.replyRegenerationFailed}
                                                        </div>
                                                    ) : (
                                                        <div key={entry.key} className="msg-assistant">
                                                            <div className="msg-assistant-body">
                                                                <ResponseMarkdown content={entry.body} isStreaming={!alternative.completed} />
                                                            </div>
                                                        </div>
                                                    ))}
                                                    {alternative.entries.some((entry) => entry.type === "text") && (
                                                        <div className="msg-response-toolbar">{renderReplyActions(alternative)}</div>
                                                    )}
                                                </section>
                                            ))}
                                        </div>
                                    );
                                })}
                            </>
                        )}
                    </div>
                </div>

                <div className="composer-area">
                    <div className="composer-box">
                        {activeFolderId && attachedFiles.length > 0 && (
                            <div className="attached-files">
                                {attachedFiles.map((file) => (
                                    <span key={file} className="attached-chip">
                                        <span>{file}</span>
                                        <button
                                            type="button"
                                            onClick={() =>
                                                setAttachments((current) => current && {
                                                    ...current,
                                                    files: current.files.filter((item) => item !== file),
                                                })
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
                                        disabled={!canChooseFolder || savingWorkspace}
                                        aria-expanded={canChooseFolder && openPopover === "folder"}
                                        onClick={() =>
                                            setOpenPopover(
                                                openPopover === "folder"
                                                    ? null
                                                    : "folder",
                                            )
                                        }
                                    >
                                        <span>
                                            {activeFolder?.name ?? t.home.noFolder}
                                        </span>
                                    </button>
                                    {canChooseFolder && openPopover === "folder" && (
                                        <div className="popover">
                                            {canClearFolder && (
                                                <button
                                                    className={`popover-item ${activeFolderId === null ? "selected" : ""}`}
                                                    type="button"
                                                    onClick={() => void handleChooseFolder(null)}
                                                >
                                                    <span className="popover-item-title">{t.home.noFolder}</span>
                                                </button>
                                            )}
                                            {folders.map((folder) => (
                                                <button
                                                    key={folder.id}
                                                    className={`popover-item ${folder.id === activeFolderId ? "selected" : ""}`}
                                                    type="button"
                                                    onClick={() => void handleChooseFolder(folder.id)}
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
                                    hidden={!activeFolderId}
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
                                                                if (activeFolderId && !attachedFiles.includes(file)) {
                                                                    setAttachments({
                                                                        folderId: activeFolderId,
                                                                        files: [...attachedFiles, file],
                                                                    });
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
                                    hidden={!activeFolderId}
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

                            <div className="composer-submit">
                                <span className="composer-execution-status" role="status">{executionStatus}</span>
                                {activeTask && isExecuting ? (
                                    <button className="send-btn" type="button" title={t.common.stop}
                                        aria-label={t.common.stop} disabled={stopping}
                                        onClick={() => stopTask.mutate(activeTask.id)}>
                                        <Square size={13} fill="currentColor" aria-hidden="true" />
                                    </button>
                                ) : (
                                    <button className="send-btn" type="button" aria-label={t.common.send}
                                        disabled={prompt.trim().length === 0 || sending || savingWorkspace || Boolean(selectedTaskId && !activeTask)}
                                        onClick={() => void handleSend()}>
                                        <ArrowUp size={15} aria-hidden="true" />
                                    </button>
                                )}
                            </div>
                        </div>
                    </div>
                </div>
            </main>

            <aside className="drawer" hidden={!drawerVisible}>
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
                        artifactQuery.isLoading ? <Loading label={t.home.artifactLoading} /> : artifactQuery.isError || artifacts.length === 0 ? (
                            <div className="empty-drawer" role="status">
                                {artifactQuery.isError ? t.home.artifactUnavailable : t.home.emptyArtifacts}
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
                                        previewQuery.isLoading ? <Loading label={t.home.artifactLoading} size="sm" layout="inline" /> : (
                                            <div role="status">{previewQuery.isError ? t.home.artifactUnavailable : t.home.artifactNoPreview}</div>
                                        )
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
