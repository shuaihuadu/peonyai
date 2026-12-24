import { Check, ChevronRight, CircleAlert, Wrench } from "lucide-react";
import { useState, type ReactElement } from "react";
import type { TimelineEntry } from "./task-conversation";

export function ConversationStep({ entry, statusLabel }: { entry: TimelineEntry; statusLabel?: string }): ReactElement {
    const [expanded, setExpanded] = useState<boolean>();
    const Icon = entry.toolStatus === "failed" ? CircleAlert : !entry.toolStatus || entry.toolStatus === "completed" ? Check : Wrench;
    const label = <><span className="step-check" data-tool-status={entry.toolStatus}><Icon size={15} aria-hidden="true" /></span>
        <span>{entry.body}</span>{statusLabel && <span className="step-status">{statusLabel}</span>}</>;
    if (entry.toolStatus && !entry.detail) return <div className="step-item step-line">{label}</div>;

    const open = expanded ?? (entry.toolStatus === "failed" || entry.toolStatus === "in_progress");
    return <details className="step-item" open={open}>
        <summary onClick={(event) => { event.preventDefault(); setExpanded(!open); }}>
            {label}
            {entry.detail && <ChevronRight className="step-chevron" size={14} aria-hidden="true" />}
        </summary>
        {entry.detail && <div className="step-detail">{entry.detail}</div>}
    </details>;
}
