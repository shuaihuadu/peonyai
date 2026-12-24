import type { ReactElement } from "react";
import { resources } from "../shared/i18n/resources";
import type { RunCompletion } from "./task-conversation";

export function ConversationRunSummary({ completion, locale }: { completion: RunCompletion; locale: keyof typeof resources }): ReactElement {
    const labels = resources[locale].home.runSummary;
    const timestamp = new Intl.DateTimeFormat(locale, { dateStyle: "short", timeStyle: "medium" }).format(new Date(completion.timestamp));
    const duration = new Intl.NumberFormat(locale, { style: "unit", unit: "second", unitDisplay: "short", maximumFractionDigits: 2 })
        .format(completion.durationMilliseconds / 1000);
    const tokens = completion.totalTokenCount === undefined ? labels.unavailable : new Intl.NumberFormat(locale).format(completion.totalTokenCount);
    return <dl className="run-summary msg-response-footer">
        <div><dt>{labels.completed}</dt><dd><time dateTime={completion.timestamp}>{timestamp}</time></dd></div>
        <div><dt>{labels.duration}</dt><dd>{duration}</dd></div>
        <div><dt>{labels.model}</dt><dd>{completion.modelId ?? labels.unavailable}</dd></div>
        <div><dt>{labels.tokens}</dt><dd>{tokens}</dd></div>
    </dl>;
}
