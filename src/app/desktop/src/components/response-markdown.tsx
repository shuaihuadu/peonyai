import { useMemo } from "react";
import { Streamdown } from "streamdown";
import { code } from "@streamdown/code";
import { createMathPlugin } from "@streamdown/math";
import { mermaid } from "@streamdown/mermaid";
import "katex/dist/katex.min.css";
import { resources } from "../shared/i18n/resources";
import { useAppStore } from "../stores/app-store";

const math = createMathPlugin({ singleDollarTextMath: true });
const plugins = { code, math, mermaid };
const shikiTheme: ["github-light", "github-dark"] = [
    "github-light",
    "github-dark",
];

export function ResponseMarkdown({
    content,
    isStreaming = false,
}: {
    content: string;
    isStreaming?: boolean;
}) {
    const theme = useAppStore((state) => state.theme);
    const locale = useAppStore((state) => state.locale);
    const showToast = useAppStore((state) => state.showToast);
    const labels = resources[locale].markdown;

    const controls = useMemo(
        () => ({
            code: {
                copy: {
                    onCopy: () => showToast(labels.copied),
                    onError: () => showToast(labels.copyFailed),
                },
                download: false,
            },
            table: true,
            mermaid: true,
        }),
        [labels.copied, labels.copyFailed, showToast],
    );

    const mermaidOptions = useMemo(
        () => ({
            config: {
                securityLevel: "strict",
                theme: theme === "dark" ? "dark" : "default",
                flowchart: { htmlLabels: false },
            },
        }),
        [theme],
    );

    return (
        <div
            className="response-markdown"
            data-md-theme={theme}
            data-streaming={isStreaming}
        >
            <Streamdown
                mode={isStreaming ? "streaming" : "static"}
                isAnimating={isStreaming}
                plugins={plugins}
                shikiTheme={shikiTheme}
                controls={controls}
                mermaid={mermaidOptions}
                linkSafety={{ enabled: false }}
            >
                {content}
            </Streamdown>
        </div>
    );
}
