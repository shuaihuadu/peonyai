import { test, expect, _electron } from "@playwright/test";
import { mkdtemp, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

test("Agent composer preserves raw input and renders sent Markdown", async () => {
    const directory = await mkdtemp(join(tmpdir(), "peonyai-composer-"));
    const environment = Object.fromEntries(Object.entries(process.env).filter(([key, value]) =>
        value !== undefined && !["ELECTRON_RUN_AS_NODE", "ELECTRON_RENDERER_URL"].includes(key),
    )) as Record<string, string>;
    const hostUrl = "https://peonyai-composer.example";
    let application: Awaited<ReturnType<typeof _electron.launch>> | undefined;
    try {
        application = await _electron.launch({
            args: [fileURLToPath(new URL("../out/main/index.js", import.meta.url))],
            env: { ...environment, PEONYAI_HOST_URL: hostUrl, PEONYAI_HOST_TOKEN: "test-token", PEONYAI_DESKTOP_DATA_DIR: directory },
        });
        const page = await application.firstWindow();
        const timestamp = new Date().toISOString();
        const task = {
            id: "created-task", title: "New task", folderId: "folder", agentId: "peony",
            status: "completed", executionMode: "PlanOnly", createdAt: timestamp, updatedAt: timestamp,
        };
        let sentPrompt: string | undefined;
        const responses: Record<string, unknown> = {
            "/health": { status: "ok" },
            "/api/agents": { adapters: [], userDefinedAgents: [] },
            "/api/folders": [{ id: "folder", name: "Workspace", path: directory }],
            "/api/settings/workspace": { defaultFolderId: "folder", defaultFolderName: "Workspace", defaultFolderPath: directory },
            "/api/tasks/created-task": task,
        };
        await page.route(`${hostUrl}/**`, async (route) => {
            const request = route.request();
            const { pathname } = new URL(request.url());
            const headers = { "Access-Control-Allow-Origin": "*", "Access-Control-Allow-Headers": "X-PeonyAI-Token, Content-Type" };
            if (pathname === "/api/tasks/created-task/events") {
                await route.fulfill({
                    headers,
                    contentType: "text/event-stream",
                    body: `id: 1\nevent: UserMessageEvent\ndata: ${JSON.stringify({ content: sentPrompt })}\n\nid: 2\nevent: RunCompletedEvent\ndata: {}\n\n`,
                });
                return;
            }
            if (pathname === "/api/tasks" && request.method() === "POST") {
                sentPrompt = (request.postDataJSON() as { prompt: string }).prompt;
                await route.fulfill({ headers, json: task });
                return;
            }
            await route.fulfill({
                headers,
                json: pathname === "/api/tasks/page"
                    ? { items: sentPrompt === undefined ? [] : [task], pageNumber: 1, totalPages: sentPrompt === undefined ? 0 : 1 }
                    : responses[pathname] ?? [],
            });
        });
        await page.reload();

        const composer = page.locator(".composer-box");
        await composer.getByRole("button", { name: "不使用文件夹", exact: true }).click();
        await composer.getByRole("button", { name: /^Workspace/ }).click();
        await expect(composer.getByRole("button", { name: "Workspace", exact: true })).toBeVisible();
        const prompt = composer.getByRole("textbox");
        await prompt.fill("English text");
        for (const imeEvent of [{ isComposing: true }, { isComposing: false, keyCode: 229 }]) {
            const accepted = await prompt.evaluate((element, payload) => element.dispatchEvent(new KeyboardEvent("keydown", {
                key: "Enter", bubbles: true, cancelable: true, ...payload,
            })), imeEvent);
            expect(accepted).toBe(true);
            await expect(prompt).toHaveValue("English text");
        }

        await prompt.press("End");
        await prompt.press("Shift+Enter");
        await expect(prompt).toHaveValue("English text\n");
        const markdown = "**Next line**\n\n- A list item\n\n```text\nExample\n```";
        const rawPrompt = `English text\n${markdown}`;
        await page.keyboard.insertText(markdown);
        await expect(prompt).toHaveValue(rawPrompt);
        const [request] = await Promise.all([
            page.waitForRequest((request) => request.url() === `${hostUrl}/api/tasks` && request.method() === "POST"),
            prompt.press("Enter"),
        ]);
        expect(request.postDataJSON()).toMatchObject({ prompt: rawPrompt, folderId: "folder" });

        const message = page.locator(".msg-user");
        await expect(message.locator('[data-streamdown="strong"]')).toHaveText("Next line");
        await expect(message.getByRole("listitem")).toHaveText("A list item");
        await expect(message.locator("pre code")).toHaveText("Example");
        await expect(message.locator("p").first()).toHaveCSS("white-space", "pre-wrap");
    } finally {
        await application?.close();
        await rm(directory, { recursive: true, force: true });
    }
});

test("folderless chat starts without a folder and never adopts the workspace default", async () => {
    const directory = await mkdtemp(join(tmpdir(), "peonyai-folderless-"));
    const environment = Object.fromEntries(Object.entries(process.env).filter(([key, value]) =>
        value !== undefined && !["ELECTRON_RUN_AS_NODE", "ELECTRON_RENDERER_URL"].includes(key),
    )) as Record<string, string>;
    const hostUrl = "https://peonyai-folderless.example";
    let application: Awaited<ReturnType<typeof _electron.launch>> | undefined;
    try {
        application = await _electron.launch({
            args: [fileURLToPath(new URL("../out/main/index.js", import.meta.url))],
            env: { ...environment, PEONYAI_HOST_URL: hostUrl, PEONYAI_HOST_TOKEN: "test-token", PEONYAI_DESKTOP_DATA_DIR: directory },
        });
        const page = await application.firstWindow();
        const timestamp = new Date().toISOString();
        const chat = {
            id: "chat", title: "First question", folderId: null, agentId: "peony-agent",
            executionMode: "PlanOnly", status: "completed", createdAt: timestamp, updatedAt: timestamp,
        };
        const workspaceTask = { ...chat, id: "workspace-task", title: "Workspace question", folderId: "folder", agentId: "codex" };
        const folder = { id: "folder", name: "Workspace", path: directory };
        const adapters = [
            { descriptor: { id: "peony", displayName: "Peony", description: "Peony", accentColor: "green" }, availability: { isAvailable: true } },
            { descriptor: { id: "codex", displayName: "Codex", description: "Codex", accentColor: "blue" }, availability: { isAvailable: true } },
        ];
        const created: [string | null, string][] = [];
        const workspaceCalls: string[] = [];
        const frames = [
            'id: 1\nevent: UserMessageEvent\ndata: {"content":"First question"}\n\n',
            'id: 2\nevent: TextDeltaEvent\ndata: {"delta":"First reply"}\n\n',
            'id: 3\nevent: RunCompletedEvent\ndata: {}\n\n',
        ];
        let hasFolder = false;
        await page.route(`${hostUrl}/**`, async (route) => {
            const request = route.request();
            const { pathname, searchParams } = new URL(request.url());
            const headers = { "Access-Control-Allow-Origin": "*", "Access-Control-Allow-Headers": "X-PeonyAI-Token, Content-Type" };
            if (pathname === "/api/tasks/chat/events") {
                const cursor = Number(searchParams.get("afterSeq"));
                await route.fulfill({ headers, contentType: "text/event-stream", body: frames.slice(cursor).join("") });
                return;
            }
            if (/\/(artifacts|changes|files)$/.test(pathname)) workspaceCalls.push(pathname);
            let json: unknown = [];
            if (pathname === "/api/tasks" && request.method() === "POST") {
                const body = request.postDataJSON() as { folderId: string | null; agentId: string };
                created.push([body.folderId, body.agentId]);
                json = body.folderId === null ? chat : workspaceTask;
            } else if (pathname === "/api/tasks/chat/messages") {
                expect(request.postDataJSON()).toEqual({ prompt: "Follow-up" });
                frames.push('id: 4\nevent: UserMessageEvent\ndata: {"content":"Follow-up"}\n\n',
                    'id: 5\nevent: TextDeltaEvent\ndata: {"delta":"Follow-up reply"}\n\n',
                    'id: 6\nevent: RunCompletedEvent\ndata: {}\n\n');
                json = chat;
            } else if (pathname === "/api/tasks/page") {
                json = { items: created.length ? [chat] : [], pageNumber: 1, totalPages: created.length ? 1 : 0 };
            } else if (pathname === "/api/tasks/chat") json = chat;
            else if (pathname === "/api/tasks/workspace-task") json = workspaceTask;
            else if (pathname === "/api/folders") json = hasFolder ? [folder] : [];
            else if (pathname === "/api/settings/workspace" && hasFolder) json = { defaultFolderId: folder.id };
            else if (pathname === "/api/agents") json = { adapters, userDefinedAgents: [] };
            else if (pathname === "/health") json = { status: "ok" };
            await route.fulfill({ headers, json });
        });
        await page.reload();

        const composer = page.locator(".composer-box");
        const prompt = composer.getByRole("textbox");
        const folderButton = composer.getByRole("button", { name: "不使用文件夹", exact: true });
        const attachment = composer.getByRole("button", { name: "引用文件", exact: true });
        const drawer = page.getByRole("button", { name: "成果与文件", exact: true });
        await expect(folderButton).toBeEnabled();
        await expect(attachment).toBeHidden();
        await prompt.fill("First question");
        await prompt.press("Enter");
        await expect(page.getByText("First reply", { exact: true })).toBeVisible();
        expect(created).toEqual([[null, "peony-agent"]]);

        hasFolder = true;
        await page.reload();
        await expect(folderButton).toBeEnabled();
        await page.locator(".task-row").filter({ hasText: chat.title }).click();
        await expect(folderButton).toBeDisabled();
        await expect(attachment).toBeHidden();
        await expect(drawer).toBeHidden();
        await prompt.fill("Follow-up");
        await prompt.press("Enter");
        await expect(page.getByText("Follow-up reply", { exact: true })).toBeVisible();
        expect(workspaceCalls).toEqual([]);

        await page.getByRole("button", { name: "新建任务", exact: true }).click();
        await composer.getByRole("button", { name: "Peony", exact: true }).click();
        await composer.getByRole("button", { name: /^Codex/ }).click();
        await prompt.fill("Workspace question");
        await prompt.press("Enter");
        await expect(page.locator(".toast")).toHaveText("请先为这个智能体选择文件夹。");
        expect(created).toHaveLength(1);
        await expect(prompt).toHaveValue("Workspace question");
        await folderButton.click();
        await composer.getByRole("button", { name: /^Workspace/ }).click();
        await expect(attachment).toBeVisible();
        await prompt.press("Enter");
        await expect(drawer).toBeVisible();
        expect(created).toEqual([[null, "peony-agent"], ["folder", "codex"]]);
        await page.getByRole("button", { name: "新建任务", exact: true }).click();
        await expect(folderButton).toBeEnabled();
        await expect(attachment).toBeHidden();
    } finally {
        await application?.close();
        await rm(directory, { recursive: true, force: true });
    }
});

test("reply actions preserve the question and restore independent feedback after reconnect", async () => {
    const directory = await mkdtemp(join(tmpdir(), "peonyai-replies-"));
    const environment = Object.fromEntries(Object.entries(process.env).filter(([key, value]) =>
        value !== undefined && !["ELECTRON_RUN_AS_NODE", "ELECTRON_RENDERER_URL"].includes(key),
    )) as Record<string, string>;
    const hostUrl = "https://peonyai-replies.example";
    let application: Awaited<ReturnType<typeof _electron.launch>> | undefined;
    try {
        application = await _electron.launch({
            args: [fileURLToPath(new URL("../out/main/index.js", import.meta.url))],
            env: { ...environment, PEONYAI_HOST_URL: hostUrl, PEONYAI_HOST_TOKEN: "test-token", PEONYAI_DESKTOP_DATA_DIR: directory },
        });
        const page = await application.firstWindow();
        const timestamp = new Date().toISOString();
        const task = {
            id: "local-task", title: "Local conversation", folderId: "folder", agentId: "peony",
            status: "completed", executionMode: "PlanOnly", createdAt: timestamp, updatedAt: timestamp,
        };
        const external = { ...task, id: "external-task", title: "External conversation", agentId: "codex" };
        type Frame = [number, string, Record<string, unknown>];
        const events: Frame[] = [
            [1, "UserMessageEvent", { content: "Question" }],
            [2, "TextDeltaEvent", { delta: "Original answer" }],
            [3, "RunCompletedEvent", {}],
        ];
        const externalEvents: Frame[] = [
            [101, "UserMessageEvent", { content: "External question" }],
            [102, "TextDeltaEvent", { delta: "External answer" }],
            [103, "RunCompletedEvent", {}],
        ];
        const cursors: number[] = [];
        const saves: [string, string][] = [];
        let rejectFeedback = false;
        const responses: Record<string, unknown> = {
            "/health": { status: "ok" },
            "/api/agents": { adapters: [], userDefinedAgents: [] },
            "/api/folders": [{ id: "folder", name: "Workspace", path: directory }],
            "/api/settings/workspace": { defaultFolderId: "folder", defaultFolderName: "Workspace", defaultFolderPath: directory },
            "/api/tasks/page": { items: [task, external], pageNumber: 1, totalPages: 1 },
            "/api/tasks/local-task": task,
            "/api/tasks/external-task": external,
        };
        await page.route(`${hostUrl}/**`, async (route) => {
            const request = route.request();
            const { pathname, searchParams } = new URL(request.url());
            const headers = { "Access-Control-Allow-Origin": "*", "Access-Control-Allow-Headers": "X-PeonyAI-Token, Content-Type" };
            if (pathname.endsWith("/events")) {
                const cursor = Number(searchParams.get("afterSeq"));
                const frames = pathname.includes(external.id) ? externalEvents : events;
                if (frames === events) cursors.push(cursor);
                await route.fulfill({
                    headers, contentType: "text/event-stream",
                    body: frames.filter(([seq]) => seq > cursor).map(([seq, type, data]) =>
                        `id: ${seq}\nevent: ${type}\ndata: ${JSON.stringify(data)}\n\n`,
                    ).join(""),
                });
            } else if (pathname === "/api/tasks/local-task/replies/3/regenerate") {
                expect(request.method()).toBe("POST");
                events.push([4, "ReplyRegenerationStartedEvent", { questionSeq: 1 }],
                    [5, "TextDeltaEvent", { delta: "**Alternate answer**" }], [6, "RunCompletedEvent", {}]);
                await route.fulfill({ headers, status: 202, json: task });
            } else if (pathname.endsWith("/feedback")) {
                expect(request.method()).toBe("PUT");
                if (rejectFeedback) {
                    await route.fulfill({ headers, status: 500, body: "Feedback unavailable" });
                    return;
                }
                const { feedback } = request.postDataJSON() as { feedback: string };
                const replySeq = Number(pathname.split("/").at(-2));
                events.push([(events.at(-1)?.[0] ?? 0) + 1, "ReplyFeedbackChangedEvent", { replySeq, feedback }]);
                saves.push([String(replySeq), feedback]);
                await route.fulfill({ headers, status: 204 });
            } else {
                await route.fulfill({ headers, json: responses[pathname] ?? [] });
            }
        });
        await page.addInitScript(() => {
            Object.defineProperty(navigator, "clipboard", {
                value: { writeText: async (text: string) => {
                    document.documentElement.dataset.copiedReply = text;
                } },
            });
        });
        await page.reload();
        const localTask = page.getByText(task.title, { exact: true });
        await localTask.click();
        await page.getByRole("button", { name: "重新生成", exact: true }).click();
        await expect(page.getByRole("region", { name: "备选回复" })).toBeVisible();
        await page.getByRole("button", { name: "切换为英语" }).click();
        const alternate = page.getByRole("region", { name: "Alternate reply" });
        await expect(alternate.getByText("Alternate answer")).toBeVisible();
        await expect(page.locator(".msg-user")).toHaveCount(1);
        await expect(page.getByText("Original answer")).toBeVisible();
        expect(cursors).toContain(3);
        await alternate.getByRole("button", { name: "Copy response" }).click();
        await expect(page.locator("html")).toHaveAttribute("data-copied-reply", "**Alternate answer**");

        const originalLike = page.getByRole("button", { name: "Like", exact: true }).first();
        const alternateDislike = alternate.getByRole("button", { name: "Dislike", exact: true });
        await originalLike.click();
        await alternateDislike.click();
        await expect(originalLike).toHaveAttribute("aria-pressed", "true");
        await expect(alternateDislike).toHaveAttribute("aria-pressed", "true");
        rejectFeedback = true;
        await alternateDislike.click();
        await expect(page.locator(".toast")).toHaveText("Feedback unavailable");
        await expect(alternateDislike).toHaveAttribute("aria-pressed", "true");
        await expect(alternateDislike).toBeEnabled();
        rejectFeedback = false;

        await application.evaluate(({ BrowserWindow }) => {
            const window = BrowserWindow.getAllWindows()[0];
            const [width, height] = window.getMinimumSize();
            window.setSize(width, height);
        });
        for (const theme of ["light", "dark"]) {
            await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
            expect(await alternateDislike.evaluate((button) => {
                const bounds = button.getBoundingClientRect();
                const accent = getComputedStyle(document.documentElement).getPropertyValue("--accent").trim();
                const selectedColor = getComputedStyle(button).color;
                const colorSample = document.createElement("span");
                colorSample.style.color = accent;
                button.append(colorSample);
                const matches = selectedColor === getComputedStyle(colorSample).color;
                colorSample.remove();
                return matches && bounds.left >= 0 && bounds.right <= innerWidth;
            })).toBe(true);
            await page.getByRole("button", { name: "Toggle theme" }).click();
        }

        await page.reload();
        await localTask.click();
        const restoredLike = page.getByRole("button", { name: "赞", exact: true }).first();
        const restoredDislike = page.getByRole("region", { name: "备选回复" }).getByRole("button", { name: "踩", exact: true });
        await expect(restoredLike).toHaveAttribute("aria-pressed", "true");
        await expect(restoredDislike).toHaveAttribute("aria-pressed", "true");
        await restoredLike.focus();
        await expect(restoredLike).toBeFocused();
        await restoredLike.press("Space");
        await expect(restoredLike).toHaveAttribute("aria-pressed", "false");
        await expect(restoredDislike).toHaveAttribute("aria-pressed", "true");
        expect(saves).toEqual([["3", "like"], ["6", "dislike"], ["3", "none"]]);

        await page.getByText(external.title, { exact: true }).click();
        await expect(page.getByText("External answer")).toBeVisible();
        await expect(page.getByRole("button", { name: "赞", exact: true })).toBeEnabled();
        await expect(page.getByRole("button", { name: "重新生成", exact: true })).toHaveCount(0);
    } finally {
        await application?.close();
        await rm(directory, { recursive: true, force: true });
    }
});
