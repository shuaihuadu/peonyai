import { createContext, useContext, useEffect, useId, useState } from "react";
import { ChevronDown, ChevronUp, Copy } from "lucide-react";
import ReactMarkdown from "react-markdown";
import type { Components } from "react-markdown";
import remarkGfm from "remark-gfm";
import remarkMath from "remark-math";
import rehypeKatex from "rehype-katex";
import type { BundledLanguage, ThemedToken } from "shiki";
import "katex/dist/katex.min.css";
import lightStyles from "github-markdown-css/github-markdown-light.css?raw";
import darkStyles from "github-markdown-css/github-markdown-dark.css?raw";
import { resources } from "../shared/i18n/resources";
import { useAppStore } from "../stores/app-store";

const themedStyles = `@layer markdown { ${lightStyles.replace(/\.markdown-body\b/g, '.response-markdown[data-md-theme="light"]')}\n${darkStyles.replace(/\.markdown-body\b/g, '.response-markdown[data-md-theme="dark"]')} }`;
const StreamingContext = createContext(false);

function CodeBlock({ code, language }: { code: string; language: string }) {
    const theme = useAppStore((state) => state.theme);
    const locale = useAppStore((state) => state.locale);
    const showToast = useAppStore((state) => state.showToast);
    const labels = resources[locale].markdown;
    const isStreaming = useContext(StreamingContext);
    const [expanded, setExpanded] = useState(true);
    const [diagram, setDiagram] = useState<{
        code: string;
        theme: string;
        svg: string;
    }>();
    const [highlightedCode, setHighlightedCode] = useState<{
        code: string;
        language: string;
        theme: string;
        tokens: ThemedToken[][];
    }>();
    const id = `markdown-mermaid-${useId().replace(/[^a-zA-Z0-9_-]/g, "")}`;
    const diagramSvg =
        !isStreaming && diagram?.code === code && diagram.theme === theme
            ? diagram.svg
            : undefined;
    const highlightedTokens =
        !isStreaming &&
        highlightedCode?.code === code &&
        highlightedCode.language === language &&
        highlightedCode.theme === theme
            ? highlightedCode.tokens
            : undefined;

    useEffect(() => {
        if (isStreaming) return;
        let cancelled = false;
        void import("shiki")
            .then(
                async ({
                    codeToTokens,
                    bundledLanguages,
                    bundledLanguagesAlias,
                }) => {
                    const normalizedLanguage = language.toLowerCase();
                    const supportedLanguage =
                        Object.hasOwn(bundledLanguages, normalizedLanguage) ||
                        Object.hasOwn(
                            bundledLanguagesAlias,
                            normalizedLanguage,
                        );
                    const result = await codeToTokens(code, {
                        lang: supportedLanguage
                            ? (normalizedLanguage as BundledLanguage)
                            : "text",
                        theme:
                            theme === "dark" ? "github-dark" : "github-light",
                    });
                    if (!cancelled)
                        setHighlightedCode({
                            code,
                            language,
                            theme,
                            tokens: result.tokens,
                        });
                },
            )
            .catch(() => {
                if (!cancelled) setHighlightedCode(undefined);
            });
        return () => {
            cancelled = true;
        };
    }, [isStreaming, language, theme, code]);

    useEffect(() => {
        if (language !== "mermaid" || isStreaming) return;
        let cancelled = false;
        void import("mermaid")
            .then(async ({ default: mermaid }) => {
                mermaid.initialize({
                    startOnLoad: false,
                    securityLevel: "strict",
                    suppressErrorRendering: true,
                    theme: theme === "dark" ? "dark" : "default",
                    flowchart: { htmlLabels: false },
                });
                const result = await mermaid.render(id, code);
                if (!cancelled) setDiagram({ code, theme, svg: result.svg });
            })
            .catch(() => {
                if (!cancelled) setDiagram(undefined);
            });
        return () => {
            cancelled = true;
        };
    }, [code, id, isStreaming, language, theme]);

    async function copyCode() {
        try {
            await navigator.clipboard.writeText(code);
            showToast(labels.copied);
        } catch {
            showToast(labels.copyFailed);
        }
    }

    return (
        <div className="markdown-code-block" data-expanded={expanded}>
            <div className="markdown-code-toolbar">
                <span>{language}</span>
                <div className="markdown-code-actions">
                    <button
                        type="button"
                        title={expanded ? labels.collapse : labels.expand}
                        aria-label={expanded ? labels.collapse : labels.expand}
                        aria-expanded={expanded}
                        aria-controls={`${id}-content`}
                        onClick={() => setExpanded(!expanded)}
                    >
                        {expanded ? (
                            <ChevronUp size={14} aria-hidden="true" />
                        ) : (
                            <ChevronDown size={14} aria-hidden="true" />
                        )}
                    </button>
                    <button
                        type="button"
                        title={labels.copy}
                        aria-label={labels.copy}
                        onClick={() => void copyCode()}
                    >
                        <Copy size={14} aria-hidden="true" />
                    </button>
                </div>
            </div>
            <div id={`${id}-content`} hidden={!expanded}>
                {diagramSvg ? (
                    <div
                        className="markdown-mermaid"
                        dangerouslySetInnerHTML={{ __html: diagramSvg }}
                    />
                ) : (
                    <pre className={highlightedTokens ? "shiki" : undefined}>
                        <code>
                            {highlightedTokens
                                ? highlightedTokens.map((line, lineIndex) => (
                                      <span className="line" key={lineIndex}>
                                          {line.map((token, tokenIndex) => (
                                              <span
                                                  key={tokenIndex}
                                                  style={{
                                                      color: token.color,
                                                      fontStyle:
                                                          (token.fontStyle ??
                                                              0) & 1
                                                              ? "italic"
                                                              : undefined,
                                                      fontWeight:
                                                          (token.fontStyle ??
                                                              0) & 2
                                                              ? "bold"
                                                              : undefined,
                                                      textDecoration:
                                                          (token.fontStyle ??
                                                              0) & 4
                                                              ? "underline"
                                                              : undefined,
                                                  }}
                                              >
                                                  {token.content}
                                              </span>
                                          ))}
                                          {lineIndex <
                                          highlightedTokens.length - 1
                                              ? "\n"
                                              : null}
                                      </span>
                                  ))
                                : code}
                        </code>
                    </pre>
                )}
            </div>
        </div>
    );
}

const components: Components = {
    pre: ({ node, children }) => {
        const codeNode = node?.children[0];
        if (codeNode?.type !== "element" || codeNode.tagName !== "code")
            return <pre>{children}</pre>;
        const code = codeNode.children
            .map((child) => (child.type === "text" ? child.value : ""))
            .join("")
            .replace(/\n$/, "");
        const className = String(codeNode.properties.className ?? "");
        const language = /language-([^\s,]+)/.exec(className)?.[1] ?? "text";
        return <CodeBlock code={code} language={language} />;
    },
    a: ({ href, children }) => (
        <a href={href || undefined} target="_blank" rel="noopener noreferrer">
            {children}
        </a>
    ),
};

export function ResponseMarkdown({
    content,
    isStreaming = false,
}: {
    content: string;
    isStreaming?: boolean;
}) {
    const theme = useAppStore((state) => state.theme);
    return (
        <>
            <style>{themedStyles}</style>
            <StreamingContext.Provider value={isStreaming}>
                <div
                    className="response-markdown"
                    data-md-theme={theme}
                    data-streaming={isStreaming}
                >
                    <ReactMarkdown
                        remarkPlugins={[remarkGfm, remarkMath]}
                        rehypePlugins={[[rehypeKatex, { trust: false }]]}
                        components={components}
                    >
                        {content}
                    </ReactMarkdown>
                </div>
            </StreamingContext.Provider>
        </>
    );
}
