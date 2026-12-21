import { useMemo } from "react";
import { Streamdown, type IconMap } from "streamdown";
import { code } from "@streamdown/code";
import { createMathPlugin } from "@streamdown/math";
import { mermaid } from "@streamdown/mermaid";
import { Check, Copy, Download, ExternalLink, Loader2, Maximize2, RotateCcw, X, ZoomIn, ZoomOut } from "lucide-react";
import "katex/dist/katex.min.css";
import { resources } from "../shared/i18n/resources";
import { useAppStore } from "../stores/app-store";

const math = createMathPlugin({ singleDollarTextMath: true });
const streamingPlugins = { math };
const plugins = { code, math, mermaid };
const icons: IconMap = {
    CheckIcon: Check,
    CopyIcon: Copy,
    DownloadIcon: Download,
    ExternalLinkIcon: ExternalLink,
    Loader2Icon: Loader2,
    Maximize2Icon: Maximize2,
    RotateCcwIcon: RotateCcw,
    XIcon: X,
    ZoomInIcon: ZoomIn,
    ZoomOutIcon: ZoomOut,
};
const shikiTheme: ["github-light", "github-dark"] = [
    "github-light",
    "github-dark",
];

export function ResponseMarkdown({
    content,
    isStreaming = false,
    localPreview = false,
}: {
    content: string;
    isStreaming?: boolean;
    localPreview?: boolean;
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
                plugins={localPreview ? undefined : isStreaming ? streamingPlugins : plugins}
                {...(localPreview ? { disallowedElements: ["img", "a"], unwrapDisallowed: true } : {})}
                shikiTheme={shikiTheme}
                controls={localPreview ? false : controls}
                icons={icons}
                mermaid={mermaidOptions}
                linkSafety={{ enabled: false }}
            >
                {content}
            </Streamdown>
        </div>
    );
}
