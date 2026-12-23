import type { ReplyFeedback, StreamedTaskEvent } from "../shared/network/host-client";

interface TimelineEntry {
    key: string;
    type: "step" | "text" | "approval" | "error";
    title?: string;
    body: string;
    detail?: string;
    approvalId?: string;
    singleUseApproval?: boolean;
    preview?: string;
}

interface Reply {
    key: string;
    entries: TimelineEntry[];
    completed: boolean;
    replySeq?: number;
}

interface ConversationTurn extends Reply {
    questionSeq?: number;
    userMessage?: string;
    preparation?: string;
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
            (eventType === "TextDeltaEvent" || eventType === "StepUpdatedEvent" || eventType === "ApprovalRequiredEvent"))) {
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
            if (payload.stepId === "peony-prepare") turn.preparation = String(payload.summary ?? "");
            else if (payload.stepId === "workspace-session-restarted") turn.workspaceSessionRestarted = true;
            else entries.push({ key: `step-${seq}`, type: "step", body: String(payload.summary ?? ""), detail: payload.detail ? String(payload.detail) : undefined });
        } else if (eventType === "ApprovalRequiredEvent") {
            entries.push({
                key: `approval-${seq}`, type: "approval", title: String(payload.title ?? ""),
                body: String(payload.description ?? ""), preview: String(payload.preview ?? ""),
                approvalId: String(payload.approvalId ?? ""), singleUseApproval: payload.singleUse === true,
            });
        } else if (eventType === "RunFailedEvent") {
            reply.completed = true;
            entries.push({ key: `err-${seq}`, type: "error", title: String(payload.errorCode ?? "Error"), body: String(payload.message ?? "") });
            alternative = undefined;
        } else if (eventType === "RunCompletedEvent") {
            reply.completed = true;
            if (entries.some((entry) => entry.type === "text" && entry.body.trim())) reply.replySeq = seq;
            alternative = undefined;
        }
    }

    return {
        turns: turns.filter((item) => item.userMessage !== undefined || item.entries.length > 0 || item.preparation !== undefined),
        feedback,
        regenerating: alternative !== undefined,
    };
}
