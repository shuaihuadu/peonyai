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
        expect(request.postDataJSON()).toMatchObject({ prompt: rawPrompt });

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
