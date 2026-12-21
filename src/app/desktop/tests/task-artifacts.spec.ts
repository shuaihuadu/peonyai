import { test, expect, _electron } from "@playwright/test";
import { once } from "node:events";
import { mkdtemp, rm, writeFile } from "node:fs/promises";
import { createServer } from "node:http";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

test("historical task reports preview and open through Electron", async () => {
    const directory = await mkdtemp(join(tmpdir(), "peonyai-artifacts-"));
    const reportPath = join(directory, "report.md");
    const textPath = join(directory, "report.txt");
    const timestamp = new Date().toISOString();
    const environment = Object.fromEntries(Object.entries(process.env).filter(([key, value]) =>
        value !== undefined && !["ELECTRON_RUN_AS_NODE", "ELECTRON_RENDERER_URL"].includes(key),
    )) as Record<string, string>;
    const task = { id: "task", title: "Saved task", folderId: "folder", agentId: "peony", status: "completed", executionMode: "PlanOnly", createdAt: timestamp, updatedAt: timestamp };
    const endpoints: Record<string, unknown> = {
        "/health": { status: "ok" },
        "/api/agents": { adapters: [], userDefinedAgents: [] },
        "/api/tasks/page": { items: [task], pageNumber: 1, totalPages: 1 },
        "/api/tasks/task": task,
        "/api/folders": [{ id: "folder", name: "Workspace", path: directory }],
        "/api/tasks/task/changes": [{ id: "change", taskId: "task", relativePath: "report.md", changeType: "Modified", diffPreview: "Added release notes", restored: false, createdAt: timestamp }],
        "/api/tasks/task/artifacts": [
            { id: "report", label: "Task report", relativePath: "report.md" },
            { id: "text", label: "Plain text report", relativePath: "report.txt" },
        ],
        "/api/tasks/task/artifacts/report": { path: reportPath, text: "# Saved report\n\n![external](https://example.com/image.png)", rows: null },
        "/api/tasks/task/artifacts/text": { path: textPath, text: null, rows: null },
        "/api/tasks/task/artifacts/unsafe": { path: join(directory, "unsafe.command") },
    };
    const server = createServer((request, response) => {
        const path = new URL(request.url ?? "/", "http://localhost").pathname;
        response.setHeader("Access-Control-Allow-Origin", "*");
        response.setHeader("Access-Control-Allow-Headers", "X-PeonyAI-Token, Content-Type");
        if (request.method === "OPTIONS") {
            response.writeHead(204).end();
        } else if (path.includes("/api/tasks/task/artifacts/") && (!Object.hasOwn(endpoints, path) || request.headers["x-peonyai-token"] !== "test-token")) {
            response.writeHead(404).end();
        } else if (path.endsWith("/events")) {
            response.writeHead(200, { "Content-Type": "text/event-stream" }).end();
        } else {
            response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify(endpoints[path] ?? []));
        }
    });
    let application: Awaited<ReturnType<typeof _electron.launch>> | undefined;
    try {
        await writeFile(textPath, "Saved report for the default application\n");
        server.listen(0, "127.0.0.1");
        await once(server, "listening");
        const address = server.address();
        if (!address || typeof address === "string") throw new Error("Artifact fixture did not bind");
        application = await _electron.launch({
            args: [fileURLToPath(new URL("../out/main/index.js", import.meta.url))],
            env: { ...environment, PEONYAI_HOST_URL: `http://127.0.0.1:${address.port}`, PEONYAI_HOST_TOKEN: "test-token", PEONYAI_DESKTOP_DATA_DIR: directory },
        });
        await application.evaluate(({ shell }, realOpen) => {
            const open = shell.openPath.bind(shell);
            shell.openPath = async (target) => {
                process.env.PEONYAI_TEST_OPENED_PATH = target;
                const result = realOpen ? await open(target) : "";
                process.env.PEONYAI_TEST_OPEN_RESULT = result;
                return result;
            };
        }, process.env.PEONYAI_TEST_REAL_OPEN === "1");
        const page = await application.firstWindow();
        await page.getByText("Saved task", { exact: true }).click();
        await page.locator(".drawer-toggle-btn").click();
        await page.getByRole("button", { name: "预览: Task report" }).click();
        await expect(page.locator(".drawer").getByRole("heading", { name: "Saved report" })).toBeVisible();
        await expect(page.locator(".drawer img")).toHaveCount(0);
        await page.getByRole("button", { name: "文件改动", exact: true }).click();
        await expect(page.getByText("Added release notes", { exact: true })).toBeVisible();
        await expect(page.getByText("已修改", { exact: true })).toBeVisible();
        await page.getByRole("button", { name: "成果预览", exact: true }).click();
        await page.getByRole("button", { name: "用默认应用打开: Plain text report" }).click();
        await expect.poll(() => application!.evaluate(() => ({ path: process.env.PEONYAI_TEST_OPENED_PATH, result: process.env.PEONYAI_TEST_OPEN_RESULT }))).toEqual({ path: textPath, result: "" });
        for (const artifact of ["unsafe", "unknown"]) {
            expect(await page.evaluate((id) => window.peonyai?.openTaskArtifact("task", id), artifact)).toBe(false);
        }
        expect(await application.evaluate(() => process.env.PEONYAI_TEST_OPENED_PATH)).toBe(textPath);
    } finally {
        await application?.close();
        server.close();
        await rm(directory, { recursive: true, force: true });
    }
});
