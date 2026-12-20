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
        const pageErrors: string[] = [];
        page.on("pageerror", (error) => pageErrors.push(error.message));
        const timestamp = new Date().toISOString();
        const schedules: ScheduleDefinition[] = [{
            id: "weekly-summary", name: "Weekly summary", trigger: { kind: "Daily", time: "08:15:00" }, agentId: "peony-agent",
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
            if (pathname === "/api/profiles") body = [{ id: "profile", name: "Sample profile", role: "", tone: "concise", bio: "", isActive: true }];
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
        await expect(page.getByLabel("重复方式")).toHaveValue("Daily");
        await expect(page.getByLabel("执行时间")).toHaveValue("08:15");
        await expect(page.locator(".form-textarea")).toHaveValue("Write a summary");
        await name.fill("Discarded draft");
        await page.getByRole("button", { name: "取消", exact: true }).click();
        expect(writes).toHaveLength(0);

        await page.getByRole("button", { name: "编辑", exact: true }).click();
        await name.fill("Updated weekly summary");
        await page.getByRole("button", { name: "保存", exact: true }).click();
        await expect(page.getByRole("heading", { name: "Updated weekly summary" })).toBeVisible();
        expect(writes).toHaveLength(1);
        expect(writes[0]).toMatchObject({ id: "weekly-summary", enabled: false, lastRunSummary: "Previous report", trigger: { kind: "Daily", time: "08:15:00" }, timeZoneId: "America/New_York" });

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
        const frequency = page.getByLabel("重复方式");
        const executionTime = page.getByLabel("执行时间");
        const tuesday = page.getByRole("checkbox", { name: "星期二", exact: true });
        const friday = page.getByRole("checkbox", { name: "星期五", exact: true });
        const monthDay = page.getByLabel("每月日期", { exact: true });
        await frequency.selectOption("Weekly");
        await expect(monthDay).toBeHidden();
        await expect(executionTime).toHaveValue("");
        await page.getByRole("button", { name: "保存", exact: true }).click();
        await expect(page.getByText("请选择执行时间。", { exact: true })).toBeVisible();
        expect(writes).toHaveLength(1);
        await executionTime.fill("14:25");
        await page.getByRole("button", { name: "保存", exact: true }).click();
        await expect(page.getByText("请至少选择一个星期。", { exact: true })).toBeVisible();
        expect(writes).toHaveLength(1);
        await tuesday.check();
        await friday.check();
        await page.getByRole("button", { name: "保存", exact: true }).click();
        await expect(page.locator(".schedule-card")).toHaveCount(2);
        expect(writes[1]).toMatchObject({ id: "", enabled: true, lastRunSummary: null, trigger: { kind: "Weekly", weekdays: ["Tuesday", "Friday"], time: "14:25:00" } });

        const newSchedule = page.locator(".schedule-card").filter({ hasText: "Another schedule" });
        await newSchedule.getByRole("button", { name: "编辑", exact: true }).click();
        await expect(frequency).toHaveValue("Weekly");
        await expect(tuesday).toBeChecked();
        await expect(friday).toBeChecked();
        await expect(executionTime).toHaveValue("14:25");
        await frequency.selectOption("Monthly");
        await expect(tuesday).toBeHidden();
        await monthDay.selectOption({ label: "31 日" });
        await page.getByRole("button", { name: "保存", exact: true }).click();
        await expect.poll(() => writes.length).toBe(3);
        expect(writes[2]).toMatchObject({ id: "new-schedule", trigger: { kind: "Monthly", dayOfMonth: 31, time: "14:25:00" } });
        await expect(newSchedule.getByText("每月 · 31 日 · 14:25", { exact: true })).toBeVisible();

        await test.step("save a one-time rule and anchored intervals in minutes and hours", async () => {
            const existing = page.locator(".schedule-card").filter({ hasText: "Updated weekly summary" });
            const edit = existing.getByRole("button", { name: "编辑", exact: true });
            const save = page.getByRole("button", { name: "保存", exact: true });
            await edit.click();
            await frequency.selectOption("Once");
            await page.getByLabel("执行日期").fill("2027-01-08");
            await executionTime.fill("08:20");
            await save.click();
            await expect(existing.getByText("仅一次 · 2027-01-08 · 08:20", { exact: true })).toBeVisible();
            expect(writes[3].trigger).toEqual({ kind: "Once", date: "2027-01-08", time: "08:20:00" });

            await edit.click();
            await frequency.selectOption("Interval");
            const date = page.getByLabel("起算日期");
            const startTime = page.getByLabel("起算时间");
            const amount = page.getByLabel("间隔", { exact: true });
            const unit = page.getByLabel("间隔单位");
            await date.fill("2027-03-14");
            await startTime.fill("02:30");
            await amount.fill("2");
            await unit.selectOption("hours");
            await save.click();
            await expect(page.getByText("所选时区在该日期没有这个时间，请重新选择。", { exact: true })).toBeVisible();
            expect(writes).toHaveLength(4);
            await date.fill("2027-01-08");
            await startTime.fill("08:20");
            await save.click();
            await expect(existing.getByText(/每 2 小时/)).toBeVisible();
            expect(writes[4].trigger).toEqual({ kind: "Interval", startAt: "2027-01-08T13:20:00Z", intervalMinutes: 120 });

            await edit.click();
            await expect(date).toHaveValue("2027-01-08");
            await expect(startTime).toHaveValue("08:20");
            await expect(amount).toHaveValue("2");
            await expect(unit).toHaveValue("hours");
            await unit.selectOption("minutes");
            await amount.fill("45");
            await save.click();
            await expect(existing.getByText(/每 45 分钟/)).toBeVisible();
            expect(writes[5].trigger).toEqual({ kind: "Interval", startAt: "2027-01-08T13:20:00Z", intervalMinutes: 45 });
        });

        await test.step("switch between Chinese and English at the narrow window size", async () => {
            await application!.evaluate(({ BrowserWindow }) => BrowserWindow.getAllWindows()[0].setContentSize(1080, 720));
            await page.getByRole("button", { name: "+ 添加定时任务", exact: true }).click();
            await page.getByRole("button", { name: "切换为英语" }).click();
            await expect(page.locator("html")).toHaveAttribute("lang", "en-US");
            await expect(page.getByLabel("Task name", { exact: true })).toBeVisible();
            const recurrence = page.getByLabel("Repeat", { exact: true });
            await expect(recurrence).toHaveValue("Daily");
            await expect(recurrence).toHaveCSS("appearance", "base-select");
            await recurrence.press("Space");
            await expect(page.locator("#schedule-trigger:open")).toBeVisible();
            await expect(page.getByRole("option", { name: "Daily", exact: true })).toHaveAttribute("value", "Daily");
            await page.keyboard.press("ArrowDown");
            await page.keyboard.press("Enter");
            await expect(recurrence).toHaveValue("Weekly");
            await expect(page.locator("#schedule-trigger:open")).toHaveCount(0);
            await expect(page.getByRole("checkbox", { name: "Monday", exact: true })).toBeVisible();
            await expect(page.getByLabel("Run time", { exact: true })).toHaveValue("");
            await expect(newSchedule.getByText("Monthly · Day 31 · 14:25", { exact: true })).toBeVisible();
            await recurrence.selectOption("Monthly");
            await page.getByLabel("Day of month", { exact: true }).selectOption({ label: "Day 31" });

            const layout = page.locator(".page-scroll");
            const pageFits = () => layout.evaluate((element) => element.scrollWidth <= element.clientWidth + 1);
            const timeZone = page.locator("#schedule-time-zone");
            const themeToggle = page.getByRole("button", { name: "Toggle theme" });
            for (const [theme, background] of [["light", "rgb(255, 255, 255)"], ["dark", "rgb(33, 33, 38)"]]) {
                await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
                expect(await pageFits()).toBe(true);
                await timeZone.click();
                await expect(page.locator("#schedule-time-zone:open")).toHaveCount(1);
                const picker = await timeZone.evaluate((select) => {
                    const style = getComputedStyle(select, "::picker(select)");
                    return { background: style.backgroundColor, overflow: style.overflowY };
                });
                expect(picker).toEqual({ background, overflow: "auto" });
                await page.keyboard.press("Escape");
                await expect(page.locator("#schedule-time-zone:open")).toHaveCount(0);
                await themeToggle.click();
            }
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

            await expect(page.locator("html")).toHaveAttribute("data-theme", "light");
            expect(await pageFits()).toBe(true);
            await page.getByRole("button", { name: "Toggle theme" }).click();
            await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
            expect(await pageFits()).toBe(true);
            await page.getByRole("button", { name: "Settings", exact: true }).click();
            await page.getByRole("button", { name: "Personal Settings", exact: true }).click();
            const workspace = page.getByText("No default workspace set", { exact: true });
            const runtime = page.locator("summary").filter({ hasText: "Runtime environments" });
            const checkAgain = page.getByRole("button", { name: "Check again", exact: true });
            await expect(workspace).toBeVisible();
            await expect(runtime).toBeVisible();
            expect((await workspace.boundingBox())!.y).toBeLessThan((await runtime.boundingBox())!.y);
            await expect(checkAgain).toBeHidden();
            await runtime.press("Enter");
            await expect(checkAgain).toBeVisible();
            expect(await pageFits()).toBe(true);
            await runtime.click();
            await expect(checkAgain).toBeHidden();
            await page.getByRole("button", { name: "File Safety", exact: true }).click();
            await expect(page.getByRole("heading", { name: "Back up files before changes" })).toBeVisible();
            expect(await pageFits()).toBe(true);
            await page.getByRole("button", { name: "Home", exact: true }).click();
            await expect(page.getByPlaceholder("Tell Peony what you'd like to get done...")).toBeVisible();
            await page.getByRole("button", { name: "Switch to Simplified Chinese" }).click();
            await expect(page.getByPlaceholder("告诉 Peony 你想完成什么……")).toBeVisible();
        });
        expect(pageErrors).toEqual([]);
    } finally {
        await application?.close();
        await rm(directory, { recursive: true, force: true });
    }
});
