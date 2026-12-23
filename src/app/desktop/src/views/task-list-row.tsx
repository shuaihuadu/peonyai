import { useEffect, useId, useRef, useState, type FormEvent, type ReactElement } from "react";
import { Ellipsis, Pencil, Pin, PinOff, Trash2 } from "lucide-react";
import { type UiDictionary } from "../shared/i18n/resources";
import { hostClient, HostRequestError, type TaskRecord } from "../shared/network/host-client";

type TaskListAction = "rename" | "pin" | "unpin" | "delete";
type DialogAction = "rename" | "delete";

interface TaskListRowProps {
    task: TaskRecord;
    active: boolean;
    agentName: string;
    folderName: string;
    running: boolean;
    text: UiDictionary;
    onSelect: () => void;
    onUpdated: (action: TaskListAction) => Promise<void>;
}

export function TaskListRow({ task, active, agentName, folderName, running, text, onSelect, onUpdated }: TaskListRowProps): ReactElement {
    const menuId = useId();
    const menu = useRef<HTMLDivElement>(null);
    const trigger = useRef<HTMLButtonElement>(null);
    const dialog = useRef<HTMLDialogElement>(null);
    const [dialogAction, setDialogAction] = useState<DialogAction | null>(null);
    const [title, setTitle] = useState("");
    const [pending, setPending] = useState(false);
    const [error, setError] = useState<string>();
    const pinned = task.pinOrder != null;

    useEffect(() => {
        if (dialogAction && !dialog.current?.open) dialog.current?.showModal();
    }, [dialogAction]);

    function openDialog(action: DialogAction) {
        menu.current?.hidePopover();
        setError(undefined);
        setTitle(task.title);
        setDialogAction(action);
    }

    function closeDialog() {
        dialog.current?.close();
        trigger.current?.focus();
        setDialogAction(null);
    }

    async function applyAction(action: TaskListAction) {
        if (pending) return;
        setPending(true);
        setError(undefined);
        try {
            switch (action) {
                case "rename": await hostClient.renameTask(task.id, title.trim()); break;
                case "delete": await hostClient.deleteTask(task.id); break;
                case "pin": await hostClient.setTaskPinned(task.id, true); break;
                case "unpin": await hostClient.setTaskPinned(task.id, false); break;
            }
            if (dialogAction) closeDialog();
            else menu.current?.hidePopover();
            await onUpdated(action);
        } catch (reason) {
            setError(reason instanceof HostRequestError && reason.code === "task.delete_unavailable"
                ? text.home.deleteTaskBusy : text.home.taskActionFailed);
        } finally {
            setPending(false);
        }
    }

    function submit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (dialogAction === "rename" && title.trim().length === 0 || dialogAction === "delete" && running) return;
        if (dialogAction) void applyAction(dialogAction);
    }

    return (
        <div className="task-row-container">
            <button type="button" className={`task-row ${active ? "active" : ""}`} onClick={onSelect}
                onContextMenu={(event) => event.preventDefault()}
                onAuxClick={(event) => {
                    if (event.button === 2 && !menu.current?.matches(":popover-open")) {
                        trigger.current?.focus({ preventScroll: true });
                        trigger.current?.click();
                    }
                }}>
                <div className="task-row-top">
                    <span className={`dot dot-${task.status}`} />
                    <span className="task-row-title">{task.title}</span>
                    {pinned && <Pin size={13} className="task-pin-icon" aria-label={text.home.unpinTask} />}
                </div>
                <div className="task-row-sub">
                    <span className="task-agent-tag">{agentName}</span>
                    <span className="task-folder-name">{folderName}</span>
                </div>
            </button>
            <button type="button" className="icon-btn task-row-actions" ref={trigger} popoverTarget={menuId}
                aria-label={text.home.taskActions} title={text.home.taskActions}>
                <Ellipsis size={16} aria-hidden="true" />
            </button>
            <div className="task-action-menu" id={menuId} popover="auto" ref={menu} aria-label={text.home.taskActions}>
                <button type="button" disabled={pending} onClick={() => openDialog("rename")}>
                    <Pencil size={15} aria-hidden="true" />{text.home.renameTask}
                </button>
                <button type="button" disabled={pending} onClick={() => void applyAction(pinned ? "unpin" : "pin")}>
                    {pinned ? <PinOff size={15} aria-hidden="true" /> : <Pin size={15} aria-hidden="true" />}
                    {pinned ? text.home.unpinTask : text.home.pinTask}
                </button>
                <button type="button" disabled={pending || running} className="task-delete" onClick={() => openDialog("delete")}>
                    <Trash2 size={15} aria-hidden="true" />{text.home.deleteTask}
                </button>
                {running && <p className="task-action-note">{text.home.deleteTaskBusy}</p>}
                {!dialogAction && error && <p className="task-action-error" role="alert">{error}</p>}
            </div>
            {dialogAction && (
                <dialog className="task-action-dialog" ref={dialog} aria-labelledby={`${menuId}-title`} onCancel={(event) => {
                    event.preventDefault();
                    if (!pending) closeDialog();
                }}>
                    <form onSubmit={submit}>
                        <h2 id={`${menuId}-title`}>{dialogAction === "rename" ? text.home.renameTask : text.home.deleteTask}</h2>
                        {dialogAction === "rename" ? (
                            <label>{text.home.taskName}<input className="form-input" value={title} maxLength={120} required onChange={(event) => setTitle(event.target.value)} /></label>
                        ) : (
                            <><strong>{task.title}</strong><p>{text.home.deleteTaskDescription}</p></>
                        )}
                        {error && <p className="task-action-error" role="alert">{error}</p>}
                        <div className="task-dialog-actions">
                            <button type="button" disabled={pending} onClick={closeDialog}>{text.common.cancel}</button>
                            <button type="submit" className={dialogAction === "delete" ? "task-delete" : ""}
                                disabled={pending || (dialogAction === "rename" ? !title.trim() : running)}>
                                {dialogAction === "rename" ? text.common.save : text.common.delete}
                            </button>
                        </div>
                    </form>
                </dialog>
            )}
        </div>
    );
}
