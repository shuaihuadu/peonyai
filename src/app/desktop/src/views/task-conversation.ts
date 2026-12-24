import type { ReplyFeedback, StreamedTaskEvent } from "../shared/network/host-client";

export interface TimelineEntry {
    key: string;
    type: "step" | "text" | "approval" | "error";
    title?: string;
    body: string;
    detail?: string;
    toolStatus?: "pending" | "in_progress" | "completed" | "failed";
    approvalId?: string;
    singleUseApproval?: boolean;
    preview?: string;
}

interface Reply {
    key: string;
    entries: TimelineEntry[];
    completed: boolean;
    replySeq?: number;
    todos?: { seq: number; items: RunTodoItem[] };
    completion?: RunCompletion;
}

export interface RunCompletion {
    timestamp: string;
    durationMilliseconds: number;
    modelId?: string;
    totalTokenCount?: number;
}

export interface RunTodoItem {
    content: string;
    status: "pending" | "in_progress" | "completed";
}

interface ConversationTurn extends Reply {
    questionSeq?: number;
    userMessage?: string;
    workspaceSessionRestarted?: boolean;
    alternatives: Reply[];
}

export function readTaskConversation(events: readonly StreamedTaskEvent[]): {
    turns: ConversationTurn[];
    feedback: Map<number, ReplyFeedback>;
    regenerating: boolean;
} {
    let turn: ConversationTurn = { key: "legacy", entries: [], completed: false, alternatives: [] };
    let alternative: Reply | undefined;
    const turns: ConversationTurn[] = [turn];
    const feedback = new Map<number, ReplyFeedback>();

    for (const event of events) {
        const { eventType, payload, seq } = event;
        if (eventType === "StepUpdatedEvent" && payload.stepId === "peony-prepare") continue;
        if (eventType === "ReplyFeedbackChangedEvent") {
            if (typeof payload.replySeq === "number" && (payload.feedback === "like" || payload.feedback === "dislike" || payload.feedback === "none")) {
                feedback.set(payload.replySeq, payload.feedback);
            }
            continue;
        }
        if (eventType === "ReplyRegenerationStartedEvent") {
            const original = turns.find((item) => item.questionSeq === payload.questionSeq);
            if (original) {
                alternative = { key: `alternative-${seq}`, entries: [], completed: false };
                original.alternatives.push(alternative);
            }
            continue;
        }

        if (eventType === "UserMessageEvent" || (!alternative && turn.completed &&
            (eventType === "TextDeltaEvent" || eventType === "StepUpdatedEvent" || eventType === "ApprovalRequiredEvent" || eventType === "RunTodoUpdatedEvent"))) {
            turn.completed = true;
            alternative = undefined;
            turn = { key: `turn-${seq}`, entries: [], completed: false, alternatives: [] };
            if (eventType === "UserMessageEvent") {
                turn.questionSeq = seq;
                turn.userMessage = String(payload.content ?? "");
            }
            turns.push(turn);
        }

        const reply = alternative ?? turn;
        const entries = reply.entries;
        if (eventType === "TextDeltaEvent") {
            const delta = String(payload.delta ?? "");
            const last = entries.at(-1);
            if (last?.type === "text") last.body += delta;
            else entries.push({ key: `text-${seq}`, type: "text", body: delta });
        } else if (eventType === "StepUpdatedEvent") {
            if (payload.stepId === "workspace-session-restarted") turn.workspaceSessionRestarted = true;
            else if (payload.stepId !== "acp-thought") {
                const status = payload.toolStatus;
                const toolStatus = status === "pending" || status === "in_progress" || status === "completed" || status === "failed" ? status : undefined;
                const key = toolStatus && typeof payload.stepId === "string" && payload.stepId ? `tool-${payload.stepId}` : `step-${seq}`;
                const existing = toolStatus ? entries.find((entry) => entry.key === key) : undefined;
                const body = typeof payload.summary === "string" && payload.summary ? payload.summary : existing?.body ?? "";
                const detail = typeof payload.detail === "string" ? payload.detail : existing?.detail;
                if (existing) Object.assign(existing, { body, detail, toolStatus });
                else entries.push({ key, type: "step", body, detail, toolStatus });
            }
        } else if (eventType === "RunTodoUpdatedEvent" && Array.isArray(payload.items)) {
            const items: RunTodoItem[] = [];
            for (const item of payload.items as unknown[]) {
                if (!item || typeof item !== "object" || !("content" in item) || typeof item.content !== "string" || !item.content.trim()) continue;
                const status = "status" in item ? item.status : undefined;
                items.push({ content: item.content, status: status === "completed" || status === "in_progress" ? status : "pending" });
            }
            reply.todos = { seq, items };
        } else if (eventType === "ApprovalRequiredEvent") {
            entries.push({
                key: `approval-${seq}`, type: "approval", title: String(payload.title ?? ""),
                body: String(payload.description ?? ""), preview: String(payload.preview ?? ""),
                approvalId: String(payload.approvalId ?? ""), singleUseApproval: payload.singleUse === true,
            });
        } else if (eventType === "RunFailedEvent") {
            reply.completed = true;
            reply.completion = undefined;
            entries.push({ key: `err-${seq}`, type: "error", title: String(payload.errorCode ?? "Error"), body: String(payload.message ?? "") });
            alternative = undefined;
        } else if (eventType === "RunCompletedEvent") {
            reply.completed = true;
            if (typeof payload.timestamp === "string" && Number.isFinite(Date.parse(payload.timestamp)) &&
                typeof payload.durationMilliseconds === "number" && Number.isSafeInteger(payload.durationMilliseconds) && payload.durationMilliseconds >= 0) {
                reply.completion = {
                    timestamp: payload.timestamp,
                    durationMilliseconds: payload.durationMilliseconds,
                    modelId: typeof payload.modelId === "string" && payload.modelId.trim() ? payload.modelId : undefined,
                    totalTokenCount: typeof payload.totalTokenCount === "number" && Number.isSafeInteger(payload.totalTokenCount) && payload.totalTokenCount >= 0 ? payload.totalTokenCount : undefined,
                };
            }
            if (entries.some((entry) => entry.type === "text" && entry.body.trim())) reply.replySeq = seq;
            alternative = undefined;
        }
    }

    return {
        turns: turns.filter((item) => item.userMessage !== undefined || item.entries.length > 0 || item.todos !== undefined || item.completion !== undefined),
        feedback,
        regenerating: alternative !== undefined,
    };
}
