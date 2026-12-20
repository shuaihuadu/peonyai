import { test, expect, _electron } from "@playwright/test";
import { mkdtemp, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import type { ScheduleDefinition } from "../src/shared/network/host-client";

test("editing a schedule keeps its identity and execution history", async () => {
    const directory = await mkdtemp(join(tmpdir(), "peonyai-schedules-"));
    const environment = Object.fromEntries(Object.entries(process.env).filter(([key, value]) =>
        value !== undefined && !["ELECTRON_RUN_AS_NODE", "ELECTRON_RENDERER_URL"].includes(key),
    )) as Record<string, string>;
    const hostUrl = "https://peonyai-schedules.example";
    let application: Awaited<ReturnType<typeof _electron.launch>> | undefined;
    try {
        application = await _electron.launch({
            args: [fileURLToPath(new URL("../out/main/index.js", import.meta.url))],
            env: { ...environment, PEONYAI_HOST_URL: hostUrl, PEONYAI_HOST_TOKEN: "test-token", PEONYAI_DESKTOP_DATA_DIR: directory },
        });
        const page = await application.firstWindow();
        const timestamp = new Date().toISOString();
        const schedules: ScheduleDefinition[] = [{
            id: "weekly-summary", name: "Weekly summary", cadence: "每天 08:15", agentId: "peony-agent",
            folderId: "folder", prompt: "Write a summary", enabled: false, lastRunSummary: "Previous report",
            updatedAt: timestamp, timeZoneId: "America/New_York",
        }];
        const writes: ScheduleDefinition[] = [];
        const runs: string[] = [];
        await page.route(`${hostUrl}/**`, async (route) => {
            const { pathname } = new URL(route.request().url());
            const method = route.request().method();
            let body: unknown = [];
            if (pathname === "/health") body = { status: "ok" };
            if (pathname === "/api/agents") body = { adapters: [], userDefinedAgents: [] };
            if (pathname === "/api/folders") body = [{ id: "folder", name: "Workspace", path: directory }];
            if (pathname === "/api/mcp") body = [{ id: "documents", name: "Documents", transportType: "Http", endpoint: "https://mcp.example", enabled: true, createdAt: timestamp }];
            if (pathname === "/api/mcp/documents/test" && method === "POST") {
                body = { success: true, message: "Connected", toolNames: ["read_document"] };
            }
            if (pathname === "/api/schedules") {
                body = schedules;
                if (method === "POST") {
                    const draft: ScheduleDefinition = route.request().postDataJSON();
                    writes.push(draft);
                    const index = schedules.findIndex((schedule) => schedule.id === draft.id);
                    const saved = { ...draft, id: draft.id || "new-schedule" };
                    if (index === -1) schedules.push(saved);
                    else schedules[index] = saved;
                    body = saved;
                }
            }
            if (pathname === "/api/schedules/weekly-summary/run" && method === "POST") {
                runs.push(pathname);
                body = { scheduleId: "weekly-summary", status: "completed", executedAt: timestamp, summary: "Manual run" };
            }
            await route.fulfill({
                headers: { "Access-Control-Allow-Origin": "*", "Access-Control-Allow-Headers": "X-PeonyAI-Token, Content-Type" },
                json: body,
            });
        });

        await page.reload();
        await page.getByRole("button", { name: "定时任务", exact: true }).click();
        await page.getByRole("button", { name: "编辑", exact: true }).click();
        const name = page.getByLabel("任务名称", { exact: true });
        await expect(name).toHaveValue("Weekly summary");
        await expect(page.getByLabel("执行频率")).toHaveValue("每天 08:15");
        await expect(page.locator(".form-textarea")).toHaveValue("Write a summary");
        await name.fill("Discarded draft");
        await page.getByRole("button", { name: "取消", exact: true }).click();
        expect(writes).toHaveLength(0);

        await page.getByRole("button", { name: "编辑", exact: true }).click();
        await name.fill("Updated weekly summary");
        await page.getByRole("button", { name: "保存", exact: true }).click();
        await expect(page.getByRole("heading", { name: "Updated weekly summary" })).toBeVisible();
        expect(writes).toHaveLength(1);
        expect(writes[0]).toMatchObject({ id: "weekly-summary", enabled: false, lastRunSummary: "Previous report", cadence: "每天 08:15", timeZoneId: "America/New_York" });

        await page.reload();
        await page.getByRole("button", { name: "定时任务", exact: true }).click();
        await expect(page.locator(".schedule-card")).toHaveCount(1);
        await expect(page.getByRole("heading", { name: "Updated weekly summary" })).toBeVisible();
        await page.getByRole("button", { name: "立即运行" }).click();
        await expect.poll(() => runs.length).toBe(1);

        await page.getByRole("button", { name: "+ 添加定时任务", exact: true }).click();
        await expect(name).toHaveValue("");
        await name.fill("Another schedule");
        await page.locator(".form-textarea").fill("Run a new task");
        await page.getByRole("button", { name: "保存", exact: true }).click();
        await expect(page.locator(".schedule-card")).toHaveCount(2);
        expect(writes[1]).toMatchObject({ id: "", enabled: true, lastRunSummary: null });

        await test.step("switch between Chinese and English at the narrow window size", async () => {
            await application!.evaluate(({ BrowserWindow }) => BrowserWindow.getAllWindows()[0].setContentSize(1080, 720));
            await page.getByRole("button", { name: "+ 添加定时任务", exact: true }).click();
            await page.getByRole("button", { name: "切换为英语" }).click();
            await expect(page.locator("html")).toHaveAttribute("lang", "en-US");
            await expect(page.getByLabel("Task name", { exact: true })).toBeVisible();
            await expect(page.getByLabel("Frequency")).toHaveValue("每天 09:00");
            await expect(page.getByRole("option", { name: "Daily at 09:00" })).toHaveAttribute("value", "每天 09:00");
            await page.getByRole("button", { name: "Cancel", exact: true }).click();

            await page.getByRole("button", { name: "Skills & Tools", exact: true }).click();
            await page.getByRole("button", { name: "MCP Servers", exact: true }).click();
            await page.getByRole("button", { name: "Test", exact: true }).click();
            await expect(page.getByRole("listitem").filter({ hasText: "read_document" })).toBeVisible();
            await page.getByRole("button", { name: "+ Add MCP server" }).click();
            await expect(page.getByLabel("Server name")).toBeVisible();
            await page.getByLabel("Server name").fill("Sample MCP");
            await expect(page.getByLabel("Connection type")).toHaveValue("Stdio");
            await page.getByRole("button", { name: "Switch to Simplified Chinese" }).click();
            await expect(page.locator("html")).toHaveAttribute("lang", "zh-CN");
            await expect(page.getByLabel("服务名称")).toHaveValue("Sample MCP");
            await expect(page.getByText("已发现工具", { exact: true })).toBeVisible();
            await page.getByRole("button", { name: "切换为英语" }).click();

            const layout = page.locator(".page-scroll");
            const pageFits = () => layout.evaluate((element) => element.scrollWidth <= element.clientWidth + 1);
            await expect(page.locator("html")).toHaveAttribute("data-theme", "light");
            expect(await pageFits()).toBe(true);
            await page.getByRole("button", { name: "Toggle theme" }).click();
            await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
            expect(await pageFits()).toBe(true);
            await page.getByRole("button", { name: "Settings", exact: true }).click();
            await page.getByRole("button", { name: "File Safety", exact: true }).click();
            await expect(page.getByRole("heading", { name: "Back up files before changes" })).toBeVisible();
            expect(await pageFits()).toBe(true);
            await page.getByRole("button", { name: "Home", exact: true }).click();
            await expect(page.getByPlaceholder("Tell Peony what you'd like to get done...")).toBeVisible();
            await page.getByRole("button", { name: "Switch to Simplified Chinese" }).click();
            await expect(page.getByPlaceholder("告诉 Peony 你想完成什么……")).toBeVisible();
        });
    } finally {
        await application?.close();
        await rm(directory, { recursive: true, force: true });
    }
});
