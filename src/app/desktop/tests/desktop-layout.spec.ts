import { test, expect, _electron } from "@playwright/test";
import { mkdtemp, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

test("Markdown responses fit Full HD and scaled desktop layouts", async () => {
    const testInfo = test.info();
    const directory = await mkdtemp(join(tmpdir(), "peonyai-layout-e2e-"));
    const desktopDirectory = fileURLToPath(new URL("../", import.meta.url));
    const environment = Object.fromEntries(
        Object.entries(process.env).filter(
            ([key, value]) =>
                value !== undefined &&
                key !== "ELECTRON_RUN_AS_NODE" &&
                key !== "ELECTRON_RENDERER_URL",
        ),
    ) as Record<string, string>;
    let application: Awaited<ReturnType<typeof _electron.launch>> | undefined;
    try {
        application = await _electron.launch({
            args: [resolve(desktopDirectory, "out/main/index.js")],
            env: {
                ...environment,
                PEONYAI_HOST_URL: "https://peonyai-layout.example",
                PEONYAI_HOST_TOKEN: "layout-test-token",
                PEONYAI_DESKTOP_DATA_DIR: directory,
            },
        });
        const page = await application.firstWindow();
        const sizing = await application.evaluate(
            ({ BrowserWindow, screen }) => ({
                bounds: BrowserWindow.getAllWindows()[0].getBounds(),
                workArea: screen.getPrimaryDisplay().workAreaSize,
            }),
        );
        expect(sizing.bounds.width).toBe(Math.min(1800, sizing.workArea.width));
        expect(sizing.bounds.height).toBe(
            Math.min(1000, sizing.workArea.height),
        );

        const wideRow = Array.from(
            { length: 12 },
            (_, index) => `Column ${index + 1}`,
        );
        const markdown = [
            "# Markdown preview",
            "",
            "A **bold** response with `inline code` and a [reference](https://example.com/docs).",
            "",
            "- First item",
            "- Second item",
            "",
            "> A quoted note.",
            "",
            "```ts",
            `const message = "${"long-code-".repeat(40)}";`,
            "```",
            "",
            `| ${wideRow.join(" | ")} |`,
            `| ${wideRow.map(() => "---").join(" | ")} |`,
            `| ${wideRow.map(() => "Table cell").join(" | ")} |`,
            "",
            `https://example.com/${"long-path-".repeat(45)}`,
            "",
            '<img src="invalid" onerror="window.markdownUnsafe = true">',
            "",
            "[unsafe](javascript:alert(1))",
            "",
            "Inline math $a^2 + b^2 = c^2$.",
            "",
            "$$",
            "\\sum_{i=1}^{n} i = \\frac{n(n+1)}{2}",
            "$$",
            "",
            "```ts",
            ...Array.from(
                { length: 40 },
                (_, index) => `const line${index + 1} = ${index + 1};`,
            ),
            "```",
            "",
            "```",
            "single line without language",
            "```",
            "",
            "```unknown-language",
            "unknown language fallback",
            "```",
            "",
            "```html",
            '<img src="invalid" onerror="window.markdownCodeUnsafe = true">',
            "```",
            "",
            "```mermaid",
            "graph LR; A[Start] --> B[Done]",
            "```",
            "",
            "```mermaid",
            "not a valid diagram",
            "```",
        ].join("\n");
        let completed = false;
        let conversationHistory: "none" | "recorded" | "legacy" = "none";
        const firstPrompt =
            "结合文件夹里的资料，提炼面向团队的核心结论与行动建议，写出一个完整的报告。\n保留这一行。";
        const secondPrompt = "请单独画出冒泡排序的 Mermaid 流程图。";
        const firstReply = "```powershell\nWrite-Output 'first reply'";
        const secondReply =
            "## 第二轮回复\n\n```mermaid\ngraph LR; A[Start] --> B[Done]\n```";
        const timestamp = new Date().toISOString();
        await page.route("https://peonyai-layout.example/**", async (route) => {
            const path = new URL(route.request().url()).pathname;
            const headers = {
                "Access-Control-Allow-Origin": "*",
                "Access-Control-Allow-Headers": "X-PeonyAI-Token, Content-Type",
            };
            if (path.endsWith("/events")) {
                if (conversationHistory !== "none") {
                    const events = [
                        ...(conversationHistory === "recorded"
                            ? [
                                  {
                                      type: "UserMessageEvent",
                                      payload: { content: firstPrompt },
                                  },
                              ]
                            : []),
                        {
                            type: "StepUpdatedEvent",
                            payload: {
                                stepId: "peony-prepare",
                                summary: "First preparation",
                            },
                        },
                        {
                            type: "TextDeltaEvent",
                            payload: { delta: firstReply },
                        },
                        { type: "RunCompletedEvent", payload: {} },
                        ...(conversationHistory === "recorded"
                            ? [
                                  {
                                      type: "UserMessageEvent",
                                      payload: { content: secondPrompt },
                                  },
                              ]
                            : []),
                        {
                            type: "StepUpdatedEvent",
                            payload: {
                                stepId: "peony-prepare",
                                summary: "Second preparation",
                            },
                        },
                        {
                            type: "TextDeltaEvent",
                            payload: { delta: secondReply },
                        },
                        ...(completed
                            ? [{ type: "RunCompletedEvent", payload: {} }]
                            : []),
                    ];
                    await route.fulfill({
                        headers,
                        contentType: "text/event-stream",
                        body: events
                            .map(
                                (event, index) =>
                                    `id: ${index + 1}\nevent: ${event.type}\ndata: ${JSON.stringify(event.payload)}\n\n`,
                            )
                            .join(""),
                    });
                    return;
                }
                const content = completed
                    ? markdown
                    : "# Markdown preview\n\n```ts\nconst pending = 1;\n```\n\n```mermaid\ngraph LR; A -->";
                const body =
                    `id: 1\nevent: StepUpdatedEvent\ndata: ${JSON.stringify({ stepId: "peony-prepare", summary: "已准备 Peony Agent（Test Provider · test-model）", detail: "Folder: Workspace", completed: true })}\n\n` +
                    `id: 2\nevent: StepUpdatedEvent\ndata: ${JSON.stringify({ stepId: "inspect-workspace", summary: "Workspace inspected", completed: true })}\n\n` +
                    `id: 3\nevent: TextDeltaEvent\ndata: ${JSON.stringify({ delta: content })}\n\n` +
                    (completed
                        ? "id: 4\nevent: RunCompletedEvent\ndata: {}\n\n"
                        : "");
                await route.fulfill({
                    headers,
                    contentType: "text/event-stream",
                    body,
                });
                return;
            }
            const responses: Record<string, unknown> = {
                "/health": { status: "ok", database: "ok" },
                "/api/agents": {
                    adapters: [
                        {
                            descriptor: {
                                id: "peony",
                                displayName: "Peony Agent",
                                description: "",
                                accentColor: "#158059",
                                origin: "Builtin",
                            },
                            availability: {
                                isAvailable: true,
                                version: "test",
                                message: null,
                            },
                        },
                    ],
                    userDefinedAgents: [],
                },
                "/api/tasks": [
                    {
                        id: "markdown-task",
                        folderId: "folder",
                        title: "Markdown preview",
                        agentId: "peony",
                        executionMode: "PlanOnly",
                        status: completed ? "completed" : "running",
                        externalSessionId: null,
                        createdAt: timestamp,
                        updatedAt: timestamp,
                    },
                ],
                "/api/folders": [
                    {
                        id: "folder",
                        name: "Workspace",
                        path: directory,
                        createdAt: timestamp,
                        updatedAt: timestamp,
                    },
                ],
                "/api/settings/workspace": {
                    defaultFolderId: "folder",
                    defaultFolderName: "Workspace",
                    defaultFolderPath: directory,
                },
            };
            await route.fulfill({
                headers,
                contentType: "application/json",
                body: JSON.stringify(responses[path] ?? []),
            });
        });
        await page.reload();
        await page.locator(".task-row").click();
        const response = page.locator(".response-markdown");
        await expect(response.locator("h1")).toHaveText("Markdown preview");
        await expect(page.locator(".msg-assistant-head")).toHaveCount(0);
        await expect(page.locator(".step-item")).toHaveCount(1);
        await expect(page.locator(".step-item summary")).toContainText(
            "Workspace inspected",
        );
        await expect(page.locator(".msg-response-footer")).toHaveText(
            "已准备 Peony Agent（Test Provider · test-model）",
        );
        const responseActions = page.locator(".msg-response-actions");
        await expect(responseActions.getByRole("button")).toHaveCount(4);
        await expect(
            responseActions.locator("button > svg.lucide"),
        ).toHaveCount(4);
        await expect(
            responseActions.getByRole("button", { name: "重新生成" }),
        ).toBeDisabled();
        await expect(
            responseActions.getByRole("button", { name: "赞", exact: true }),
        ).toBeDisabled();
        await expect(
            responseActions.getByRole("button", { name: "踩", exact: true }),
        ).toBeDisabled();
        await expect(
            responseActions.getByRole("button", { name: "复制回复" }),
        ).toBeEnabled();
        expect(
            await response.evaluate((element) => {
                const footer = document.querySelector(".msg-response-footer")!;
                return Boolean(
                    element.compareDocumentPosition(footer) &
                    Node.DOCUMENT_POSITION_FOLLOWING,
                );
            }),
        ).toBe(true);
        await expect(response.locator("pre code").first()).toContainText(
            "const pending = 1;",
        );
        await expect(response.locator("pre.shiki")).toHaveCount(0);
        await expect(response.locator(".markdown-mermaid svg")).toHaveCount(0);
        await expect(response.locator("pre code").last()).toContainText(
            "graph LR; A -->",
        );

        completed = true;
        await page.reload();
        await page.locator(".task-row").click();
        await expect(response).toHaveCSS("font-size", "14px");
        await expect(response).toHaveCSS("line-height", "22.4px");
        await expect(response.locator("h1")).toHaveCSS("font-size", "20px");
        await expect(response.locator("h1")).toHaveCSS(
            "border-bottom-width",
            "0px",
        );
        await expect(response.locator("p").first()).toHaveCSS(
            "margin-bottom",
            "10px",
        );
        const quoteBorderWidth = await response
            .locator("blockquote")
            .evaluate((element) =>
                parseFloat(getComputedStyle(element).borderLeftWidth),
            );
        expect(quoteBorderWidth).toBeGreaterThan(1);
        expect(quoteBorderWidth).toBeLessThanOrEqual(2);
        await expect(response.locator("strong")).toHaveText("bold");
        await expect(response.locator("ul li")).toHaveCount(2);
        await expect(response.locator("blockquote")).toContainText(
            "A quoted note.",
        );
        await expect(response.locator("table th")).toHaveCount(12);
        await expect(
            response.locator('a[href="https://example.com/docs"]'),
        ).toHaveAttribute("target", "_blank");
        await expect(response.locator("img")).toHaveCount(0);
        await expect(response).toContainText("<img");
        await expect(response.locator('a[href^="javascript:"]')).toHaveCount(0);
        await expect(
            response.getByRole("link", { name: "unsafe", exact: true }),
        ).toHaveCount(0);
        await expect(response.locator(".katex")).toHaveCount(2);
        await expect(response.locator(".katex-display")).toHaveCount(1);
        const keyword = response.locator("pre.shiki code .line > span").first();
        await expect(keyword).toHaveText("const");
        const lightKeywordColor = await keyword.evaluate(
            (element) => getComputedStyle(element).color,
        );
        await expect(
            response
                .locator("pre.shiki code")
                .filter({ hasText: "window.markdownCodeUnsafe" }),
        ).toHaveText(
            '<img src="invalid" onerror="window.markdownCodeUnsafe = true">',
        );
        expect(
            await page.evaluate(() => "markdownCodeUnsafe" in globalThis),
        ).toBe(false);
        await expect(response.locator(".markdown-mermaid svg")).toHaveCount(1);
        await expect(response.locator(".markdown-mermaid svg")).toContainText(
            "Start",
        );
        await expect(
            response
                .locator("pre code")
                .filter({ hasText: "not a valid diagram" }),
        ).toBeVisible();
        await expect(
            response
                .locator("pre code")
                .filter({ hasText: "single line without language" }),
        ).toBeVisible();
        await expect(
            response
                .locator("pre code")
                .filter({ hasText: "unknown language fallback" }),
        ).toBeVisible();

        const codeBlocks = response.locator(".markdown-code-block");
        for (const block of await codeBlocks.all()) {
            await expect(block.locator("button > svg.lucide")).toHaveCount(2);
            const codeStyle = await block.evaluate((element) => {
                const source = element.querySelector("pre");
                return source
                    ? {
                          border: getComputedStyle(source).borderTopWidth,
                          radius: getComputedStyle(source).borderTopLeftRadius,
                          background: getComputedStyle(source).backgroundColor,
                          blockBackground:
                              getComputedStyle(element).backgroundColor,
                      }
                    : null;
            });
            if (codeStyle) {
                expect(codeStyle.border).toBe("0px");
                expect(codeStyle.radius).toBe("0px");
                expect(codeStyle.background).toBe(codeStyle.blockBackground);
            }
            const collapse = block.getByRole("button", { name: "收起代码" });
            await expect(collapse).toHaveAttribute("aria-expanded", "true");
            await collapse.click();
            await expect(
                block.locator("pre, .markdown-mermaid"),
            ).not.toBeVisible();
            await expect(block.locator(".markdown-code-toolbar")).toBeVisible();
            const collapsedHeight = await block.evaluate((element) => {
                const toolbar = element.querySelector(
                    ".markdown-code-toolbar",
                )!;
                return (
                    element.getBoundingClientRect().height -
                    toolbar.getBoundingClientRect().height
                );
            });
            expect(collapsedHeight).toBeLessThanOrEqual(3);
            await expect(
                block.getByRole("button", { name: "复制代码" }),
            ).toBeVisible();
            const expand = block.getByRole("button", { name: "展开代码" });
            await expect(expand).toHaveAttribute("aria-expanded", "false");
            await expand.click();
            await expect(block.locator("pre, .markdown-mermaid")).toBeVisible();
        }

        const longBlock = response
            .locator(".markdown-code-block")
            .filter({ hasText: "const line1 = 1;" });
        await expect(longBlock.locator("pre code")).toContainText(
            "const line40 = 40;",
        );
        await longBlock.getByRole("button", { name: "收起代码" }).click();
        await expect(longBlock.locator("pre")).not.toBeVisible();
        await page.evaluate(() => {
            Object.defineProperty(navigator, "clipboard", {
                configurable: true,
                value: {
                    writeText: async (text: string) => {
                        (
                            globalThis as typeof globalThis & {
                                markdownCopied?: string;
                            }
                        ).markdownCopied = text;
                    },
                },
            });
        });
        await responseActions.getByRole("button", { name: "复制回复" }).click();
        await expect
            .poll(() =>
                page.evaluate(
                    () =>
                        (
                            globalThis as typeof globalThis & {
                                markdownCopied?: string;
                            }
                        ).markdownCopied,
                ),
            )
            .toBe(markdown);
        await longBlock.getByRole("button", { name: "复制代码" }).click();
        await expect
            .poll(() =>
                page.evaluate(
                    () =>
                        (
                            globalThis as typeof globalThis & {
                                markdownCopied?: string;
                            }
                        ).markdownCopied,
                ),
            )
            .toBe(
                Array.from(
                    { length: 40 },
                    (_, index) => `const line${index + 1} = ${index + 1};`,
                ).join("\n"),
            );
        await longBlock.getByRole("button", { name: "展开代码" }).click();
        await expect(response).toHaveCSS(
            "background-color",
            "rgba(0, 0, 0, 0)",
        );
        await expect(response.locator("h1")).toHaveCSS("font-size", "20px");

        await page.locator(".drawer-toggle-btn").click();
        for (const viewport of [
            { width: 1920, height: 1080 },
            { width: 1536, height: 864 },
            { width: 1280, height: 800 },
            { width: 1080, height: 720 },
        ]) {
            await application.evaluate(({ BrowserWindow }, size) => {
                BrowserWindow.getAllWindows()[0].setContentSize(
                    size.width,
                    size.height,
                );
            }, viewport);
            await expect
                .poll(() => page.evaluate(() => innerWidth))
                .toBe(viewport.width);
            const metrics = await page.evaluate(() => {
                const body = document.querySelector(".response-markdown")!;
                const code = body.querySelector("pre")!;
                const table = body.querySelector("table")!;
                const stage = document.querySelector(".stage-scroll")!;
                return {
                    rootOverflow:
                        document.documentElement.scrollWidth > innerWidth,
                    stageOverflow: stage.scrollWidth > stage.clientWidth,
                    scrollbarWidth:
                        stage.getBoundingClientRect().width - stage.clientWidth,
                    codeScrolls: code.scrollWidth > code.clientWidth,
                    tableScrolls: table.scrollWidth > table.clientWidth,
                    width: document
                        .querySelector(".stage-inner")!
                        .getBoundingClientRect().width,
                    composerWidth: document
                        .querySelector(".composer-box")!
                        .getBoundingClientRect().width,
                };
            });
            expect(metrics.rootOverflow).toBe(false);
            expect(metrics.stageOverflow).toBe(false);
            expect(metrics.codeScrolls).toBe(true);
            expect(metrics.tableScrolls).toBe(true);
            expect(metrics.width).toBeLessThanOrEqual(960);
            expect(
                Math.abs(metrics.composerWidth - metrics.width),
            ).toBeLessThanOrEqual(metrics.scrollbarWidth + 1);
            if (viewport.width === 1920) expect(metrics.width).toBe(960);
            await page.locator(".stage-scroll").evaluate((element) => {
                element.scrollTop = 0;
            });
            await page.screenshot({
                path: testInfo.outputPath(
                    `markdown-${viewport.width}-light.png`,
                ),
            });
            await page.getByRole("button", { name: "切换深浅模式" }).click();
            await expect(response).toHaveAttribute("data-md-theme", "dark");
            await expect(keyword).not.toHaveCSS("color", lightKeywordColor);
            await expect(response.locator(".markdown-mermaid svg")).toHaveCount(
                1,
            );
            await page.screenshot({
                path: testInfo.outputPath(
                    `markdown-${viewport.width}-dark.png`,
                ),
            });
            if (viewport.width === 1080) {
                const footer = page.locator(".msg-response-footer");
                await footer.scrollIntoViewIfNeeded();
                await expect(footer).toBeVisible();
                const footerFits = await footer.evaluate((element) => {
                    const bounds = element.getBoundingClientRect();
                    const parent =
                        element.parentElement!.getBoundingClientRect();
                    return (
                        bounds.left >= parent.left &&
                        bounds.right <= parent.right
                    );
                });
                expect(footerFits).toBe(true);
                const actions = await responseActions.boundingBox();
                const metadata = await footer.boundingBox();
                expect(actions).not.toBeNull();
                expect(metadata).not.toBeNull();
                expect(
                    actions!.y + actions!.height <= metadata!.y ||
                        actions!.x + actions!.width <= metadata!.x,
                ).toBe(true);
                await page.screenshot({
                    path: testInfo.outputPath("response-footer-1080-dark.png"),
                });
            }
            await page.getByRole("button", { name: "切换深浅模式" }).click();
            await expect(response).toHaveAttribute("data-md-theme", "light");
            await expect(keyword).toHaveCSS("color", lightKeywordColor);
            await expect(response.locator(".markdown-mermaid svg")).toHaveCount(
                1,
            );
        }

        conversationHistory = "recorded";
        completed = false;
        await page.reload();
        await page.locator(".task-row").click();
        await expect(page.locator(".msg-user")).toHaveText([
            firstPrompt,
            secondPrompt,
        ]);
        await expect(response).toHaveCount(2);
        await expect(response.first().locator("pre.shiki")).toHaveCount(1);
        await expect(
            response.last().locator("pre.shiki, .markdown-mermaid svg"),
        ).toHaveCount(0);

        completed = true;
        await page.reload();
        await page.locator(".task-row").click();
        await expect(page.locator(".msg-user")).toHaveText([
            firstPrompt,
            secondPrompt,
        ]);
        await expect(response).toHaveCount(2);
        await expect(response.first().locator("pre code")).toHaveText(
            "Write-Output 'first reply'",
        );
        await expect(response.last().locator("h2")).toHaveText("第二轮回复");
        await expect(
            response.last().locator(".markdown-mermaid svg"),
        ).toHaveCount(1);
        await expect(page.locator(".msg-response-footer")).toHaveText([
            "First preparation",
            "Second preparation",
        ]);
        await page.evaluate(() => {
            Object.defineProperty(navigator, "clipboard", {
                configurable: true,
                value: {
                    writeText: async (text: string) => {
                        (
                            globalThis as typeof globalThis & {
                                markdownCopied?: string;
                            }
                        ).markdownCopied = text;
                    },
                },
            });
        });
        for (const [index, expected] of [firstReply, secondReply].entries()) {
            await responseActions
                .nth(index)
                .getByRole("button", { name: "复制回复" })
                .click();
            await expect
                .poll(() =>
                    page.evaluate(
                        () =>
                            (
                                globalThis as typeof globalThis & {
                                    markdownCopied?: string;
                                }
                            ).markdownCopied,
                    ),
                )
                .toBe(expected);
        }
        await page.locator(".stage-scroll").evaluate((element) => {
            element.scrollTop = 0;
        });
        await page.screenshot({
            path: testInfo.outputPath("conversation-two-turns.png"),
        });

        conversationHistory = "legacy";
        await page.reload();
        await page.locator(".task-row").click();
        await expect(page.locator(".msg-user")).toHaveText("Markdown preview");
        await expect(response).toHaveCount(2);
        await expect(
            response.last().locator(".markdown-mermaid svg"),
        ).toHaveCount(1);
    } finally {
        await application?.close();
        await rm(directory, { recursive: true, force: true });
    }
});
