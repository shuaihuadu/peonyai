import { useEffect, useState } from "react";
import "./workbench.css";

interface RuntimeDescriptor {
    id: string;
    name: string;
    kind: string;
    available: boolean;
}

interface WorkspaceResponse {
    id: string;
    name: string;
    path: string;
}

interface TaskResponse {
    id: string;
    workspaceId: string;
    prompt: string;
    status: string;
    output: string;
    runtimeId: string;
    createdAt: string;
}

const localHostUrl = "http://127.0.0.1:7845";

export default function LocalWorkbench() {
    const [runtimes, setRuntimes] = useState<RuntimeDescriptor[]>([]);
    const [selectedRuntime, setSelectedRuntime] = useState("maf");
    const [workspaces, setWorkspaces] = useState<WorkspaceResponse[]>([]);
    const [selectedWorkspace, setSelectedWorkspace] = useState<WorkspaceResponse | null>(null);
    const [tasks, setTasks] = useState<TaskResponse[]>([]);
    const [selectedTask, setSelectedTask] = useState<TaskResponse | null>(null);
    const [workspacePath, setWorkspacePath] = useState("/tmp/peonyai-smoke");
    const [prompt, setPrompt] = useState("");

    useEffect(() => {
        void loadRuntimes();
        void loadWorkspaces();
    }, []);

    useEffect(() => {
        if (!selectedWorkspace) return;
        void loadTasks(selectedWorkspace.id);
    }, [selectedWorkspace]);

    useEffect(() => {
        if (!selectedTask || selectedTask.status !== "running") return;

        const timer = window.setInterval(() => {
            void fetch(`${localHostUrl}/api/tasks/${selectedTask.id}`)
                .then((response) => response.json() as Promise<TaskResponse>)
                .then((task) => {
                    setSelectedTask(task);
                    if (selectedWorkspace) void loadTasks(selectedWorkspace.id);
                });
        }, 1000);

        return () => window.clearInterval(timer);
    }, [selectedTask, selectedWorkspace]);

    const loadRuntimes = async (): Promise<void> => {
        const response = await fetch(`${localHostUrl}/api/runtimes`);
        if (!response.ok) return;
        setRuntimes(await response.json() as RuntimeDescriptor[]);
    };

    const loadWorkspaces = async (): Promise<void> => {
        const response = await fetch(`${localHostUrl}/api/workspaces`);
        if (!response.ok) return;
        const items = await response.json() as WorkspaceResponse[];
        setWorkspaces(items);
        if (!selectedWorkspace && items[0]) setSelectedWorkspace(items[0]);
    };

    const loadTasks = async (workspaceId: string): Promise<void> => {
        const response = await fetch(`${localHostUrl}/api/workspaces/${workspaceId}/tasks`);
        if (!response.ok) return;
        const items = await response.json() as TaskResponse[];
        setTasks(items);
        if (!selectedTask && items[0]) setSelectedTask(items[0]);
    };

    const addWorkspace = async (): Promise<void> => {
        const response = await fetch(`${localHostUrl}/api/workspaces`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ path: workspacePath }),
        });
        if (!response.ok) return;
        const workspace = await response.json() as WorkspaceResponse;
        setWorkspaces((items) => [workspace, ...items.filter((item) => item.id !== workspace.id)]);
        setSelectedWorkspace(workspace);
    };

    const selectRuntime = async (runtimeId: string): Promise<void> => {
        const response = await fetch(`${localHostUrl}/api/runtimes/${runtimeId}/select`, { method: "POST" });
        if (!response.ok) return;
        setSelectedRuntime(runtimeId);
    };

    const submitTask = async (): Promise<void> => {
        if (!selectedWorkspace || !prompt.trim()) return;
        const response = await fetch(`${localHostUrl}/api/workspaces/${selectedWorkspace.id}/tasks`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ prompt: prompt.trim() }),
        });
        if (!response.ok) return;
        const task = await response.json() as TaskResponse;
        setTasks((items) => [task, ...items]);
        setSelectedTask(task);
        setPrompt("");
    };

    return (
        <main className="workbench">
            <aside className="workbench-sidebar">
                <header className="brand-row">
                    <span className="brand-mark">P</span>
                    <span>
                        <span className="brand-name">Peony AI</span>
                        <span className="brand-subtitle">Local Workbench</span>
                    </span>
                </header>

                <section className="sidebar-section">
                    <p className="section-label">Workspace</p>
                    <div className="workspace-row">
                        <input className="path-input" value={workspacePath} onChange={(event) => setWorkspacePath(event.target.value)} aria-label="Workspace path" />
                        <button className="icon-button" type="button" onClick={() => void addWorkspace()} aria-label="Add workspace">+</button>
                    </div>
                </section>

                <section className="sidebar-section">
                    <p className="section-label">Workspaces</p>
                    <div className="task-list">
                        {workspaces.map((workspace) => (
                            <button className={`task-item ${selectedWorkspace?.id === workspace.id ? "active" : ""}`} type="button" key={workspace.id} onClick={() => setSelectedWorkspace(workspace)}>
                                <span className="task-item-title">{workspace.name}</span>
                                <span className="task-item-meta">{workspace.path}</span>
                            </button>
                        ))}
                    </div>
                </section>

                <section className="sidebar-section">
                    <p className="section-label">Tasks</p>
                    <div className="task-list">
                        {tasks.map((task) => (
                            <button className={`task-item ${selectedTask?.id === task.id ? "active" : ""}`} type="button" key={task.id} onClick={() => setSelectedTask(task)}>
                                <span className="task-item-title">{task.prompt}</span>
                                <span className="task-item-meta">{task.status} · {task.runtimeId}</span>
                            </button>
                        ))}
                    </div>
                </section>

                <section className="sidebar-section" style={{ marginTop: "auto" }}>
                    <p className="section-label">Agent Runtime</p>
                    <div className="runtime-row">
                        <span className={`runtime-dot ${runtimes.find((runtime) => runtime.id === selectedRuntime)?.available ? "" : "offline"}`} />
                        <select className="runtime-select" value={selectedRuntime} onChange={(event) => void selectRuntime(event.target.value)}>
                            {runtimes.map((runtime) => (
                                <option value={runtime.id} key={runtime.id} disabled={!runtime.available && runtime.id !== "maf"}>
                                    {runtime.name}{runtime.available ? "" : " (not found)"}
                                </option>
                            ))}
                        </select>
                    </div>
                </section>
            </aside>

            <section className="workbench-main">
                <header className="task-toolbar">
                    <h1>{selectedTask?.prompt ?? "New local task"}</h1>
                    <span className="status-chip">{selectedTask?.status ?? "Ready"}</span>
                </header>

                <div className="task-stream">
                    {selectedTask ? (
                        <>
                            <article className="message">
                                <div className="message-role">You</div>
                                <div className="message-content">{selectedTask.prompt}</div>
                            </article>
                            <article className="message">
                                <div className="message-role">{selectedTask.runtimeId}</div>
                                <div className="message-content message-output">{selectedTask.output || "Waiting for runtime..."}</div>
                            </article>
                        </>
                    ) : (
                        <div className="empty-state">Choose or add a workspace, then describe the task you want to complete.</div>
                    )}
                </div>

                <footer className="composer">
                    <div className="composer-shell">
                        <textarea className="task-input" value={prompt} onChange={(event) => setPrompt(event.target.value)} placeholder="Prepare a document, analyze a spreadsheet, run a script, or research a topic..." />
                        <div className="composer-toolbar">
                            <span className="task-item-meta">Local workspace · no Docker</span>
                            <button className="primary-button" type="button" onClick={() => void submitTask()} disabled={!selectedWorkspace || !prompt.trim()}>
                                Run task
                            </button>
                        </div>
                    </div>
                </footer>
            </section>

            <aside className="workbench-inspector">
                <header className="panel-heading">
                    <h2>Artifacts</h2>
                    <button className="secondary-button" type="button">Changes</button>
                </header>
                <div className="inspector-body">
                    {selectedTask?.output ? (
                        <article className="artifact">
                            <div className="artifact-header">Task output</div>
                            <pre className="artifact-output">{selectedTask.output}</pre>
                        </article>
                    ) : (
                        <p className="empty-state">Generated documents, spreadsheets, scripts, reports, and diffs will appear here.</p>
                    )}
                </div>
            </aside>
        </main>
    );
}
