import { Copy, RotateCcw, ThumbsDown, ThumbsUp } from "lucide-react";
import type { resources } from "../shared/i18n/resources";
import type { ReplyFeedback } from "../shared/network/host-client";

interface ReplyActionsProps {
    labels: (typeof resources)["en-US"]["home"];
    feedback: ReplyFeedback;
    canGiveFeedback: boolean;
    canRegenerate: boolean;
    pendingFeedback: boolean;
    onCopy: () => void;
    onRegenerate: () => void;
    onFeedback: (feedback: ReplyFeedback) => void;
}

export function ReplyActions({ labels, feedback, canGiveFeedback, canRegenerate, pendingFeedback, onCopy, onRegenerate, onFeedback }: ReplyActionsProps) {
    return (
        <div className="msg-response-actions">
            {canRegenerate && (
                <button type="button" title={labels.regenerateTextOnly} aria-label={labels.regenerate} onClick={onRegenerate}>
                    <RotateCcw size={16} aria-hidden="true" />
                </button>
            )}
            <button type="button" title={labels.copyResponse} aria-label={labels.copyResponse} onClick={onCopy}>
                <Copy size={16} aria-hidden="true" />
            </button>
            {canGiveFeedback && (
                <>
                    <button type="button" title={labels.likeResponse} aria-label={labels.likeResponse} aria-pressed={feedback === "like"} disabled={pendingFeedback} onClick={() => onFeedback(feedback === "like" ? "none" : "like")}>
                        <ThumbsUp size={16} aria-hidden="true" />
                    </button>
                    <button type="button" title={labels.dislikeResponse} aria-label={labels.dislikeResponse} aria-pressed={feedback === "dislike"} disabled={pendingFeedback} onClick={() => onFeedback(feedback === "dislike" ? "none" : "dislike")}>
                        <ThumbsDown size={16} aria-hidden="true" />
                    </button>
                </>
            )}
        </div>
    );
}
