import { test, expect, _electron } from "@playwright/test";
import { mkdtemp, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import type { TaskRecord } from "../src/shared/network/host-client";

const LOGO_ANIMATION_IDS = "01 04 07 08 11 13 15 20 21 23 28 31 33 35 37 42 46 47".split(" ");

test("shared Loading repeats one effect and follows real pending states", async () => {
    test.setTimeout(60000);
    const directory = await mkdtemp(join(tmpdir(), "peonyai-loading-"));
    const environment = Object.fromEntries(Object.entries(process.env).filter(([key, value]) =>
        value !== undefined && !["ELECTRON_RUN_AS_NODE", "ELECTRON_RENDERER_URL"].includes(key),
    )) as Record<string, string>;
    const hostUrl = "https://peonyai-loading.example";
    const gates = new Map<string, Promise<void>>();
    const releases: Array<() => void> = [];
    const hold = (path: string): (() => void) => {
        let release!: () => void;
        gates.set(path, new Promise<void>((resolve) => { release = resolve; }));
        releases.push(release);
        return () => { gates.delete(path); release(); };
    };
    let application: Awaited<ReturnType<typeof _electron.launch>> | undefined;
    try {
        application = await _electron.launch({
            args: [fileURLToPath(new URL("../out/main/index.js", import.meta.url))],
            env: { ...environment, PEONYAI_HOST_URL: hostUrl, PEONYAI_HOST_TOKEN: "test-token", PEONYAI_DESKTOP_DATA_DIR: directory },
        });
        const page = await application.firstWindow();
        page.setDefaultTimeout(5000);
        const pageErrors: string[] = [];
        page.on("pageerror", (error) => pageErrors.push(error.message));
        await page.addInitScript(() => { Math.random = () => Number(localStorage.getItem("loading-test-effect") ?? "0"); });
        await page.emulateMedia({ reducedMotion: "no-preference" });
        const timestamp = new Date().toISOString();
        const task: TaskRecord = {
            id: "loading-task", title: "Loading fixture task", folderId: "folder", agentId: "peony", status: "completed",
            executionMode: "PlanOnly", externalSessionId: null, createdAt: timestamp, updatedAt: timestamp,
        };
        const tasksPath = "/api/tasks/page";
        const artifactsPath = `/api/tasks/${task.id}/artifacts`;
        const headers = { "Access-Control-Allow-Origin": "*", "Access-Control-Allow-Headers": "X-PeonyAI-Token, Content-Type" };
        let taskItems: TaskRecord[] = [];
        let artifacts = [
            { id: "report", label: "Ready report", relativePath: "report.md" },
            { id: "failed", label: "Failed report", relativePath: "failed.md" },
            { id: "cancelled", label: "Cancelled report", relativePath: "cancelled.md" },
        ];
        await page.route(`${hostUrl}/**`, async (route) => {
            const { pathname } = new URL(route.request().url());
            await gates.get(pathname);
            let body: unknown = [];
            if (pathname === "/health") body = { status: "ok" };
            if (pathname === "/api/agents") body = { adapters: [], userDefinedAgents: [] };
            if (pathname === "/api/folders") body = [{ id: "folder", name: "Workspace", path: directory }];
            if (pathname === tasksPath) body = { items: taskItems, pageNumber: 1, totalPages: taskItems.length ? 1 : 0 };
            if (pathname === `/api/tasks/${task.id}`) body = task;
            if (pathname === artifactsPath) body = artifacts;
            if (pathname === `${artifactsPath}/report`) body = { path: "report.md", text: "# Ready content", rows: null };
            if (pathname === `${artifactsPath}/failed`) {
                await route.fulfill({ status: 500, headers, json: { detail: "Controlled preview failure" } });
                return;
            }
            if (pathname.endsWith("/events")) {
                await route.fulfill({ headers, contentType: "text/event-stream", body: "event: RunCompletedEvent\ndata: {}\n\n" });
                return;
            }
            await route.fulfill({ headers, json: body });
        });

        const loading = page.locator(".task-nav .loading");
        const logo = loading.locator("[data-logo-animation]");
        for (const [index, effect] of LOGO_ANIMATION_IDS.entries()) {
            await page.evaluate((value) => localStorage.setItem("loading-test-effect", String(value)), (index + 0.5) / LOGO_ANIMATION_IDS.length);
            const releaseTasks = hold(tasksPath);
            await page.reload();
            await expect(logo).toHaveAttribute("data-logo-animation", effect);
            await expect(logo.locator("svg")).toHaveCount(1);
            await expect(logo.locator('image[href^="data:image/png;base64,"]')).toHaveCount(3);
            await expect(page.locator(".welcome-logo")).toHaveAttribute("data-logo-animation", effect);
            await expect(loading).toHaveAttribute("role", "status");
            expect(await logo.evaluate((element) => ({ width: element.getBoundingClientRect().width, height: element.getBoundingClientRect().height })))
                .toEqual({ width: 32, height: 32 });
            const references = await page.locator(".loading-logo, .welcome-logo").evaluateAll((elements) => {
                const ids = elements.flatMap((element) => Array.from(element.querySelectorAll("[id]"), (node) => node.id));
                const invalid = elements.flatMap((element) => Array.from(element.querySelectorAll("*"))).filter((node) => {
                    const root = node.closest(".loading-logo, .welcome-logo");
                    const targets = Array.from(node.attributes).flatMap((attribute) =>
                        attribute.localName === "href" && attribute.value.startsWith("#") ? [attribute.value.slice(1)]
                            : Array.from(attribute.value.matchAll(/url\(['"]?#([^)'"\s]+)['"]?\)/g), (match) => match[1]));
                    if (node.localName === "style") targets.push(...Array.from((node.textContent ?? "").matchAll(/#(logo-[\w-]+)/g), (match) => match[1]));
                    return targets.some((id) => !root?.contains(document.getElementById(id)));
                });
                return { unique: new Set(ids).size === ids.length, invalid: invalid.length };
            });
            expect(references).toEqual({ unique: true, invalid: 0 });
            const timings = await logo.evaluate((element) => element.getAnimations({ subtree: true }).map((animation) => animation.effect!.getComputedTiming()));
            expect(timings.length).toBeGreaterThan(0);
            expect(timings.every((timing) => Number.isFinite(timing.endTime) && timing.iterations === 1)).toBe(true);
            if (index === 0) {
                const startTimes = await logo.evaluate((element) => element.getAnimations({ subtree: true }).map((animation) => animation.startTime));
                await expect.poll(() => logo.evaluate((element) => element.getAnimations({ subtree: true }).map((animation) => animation.startTime))).not.toEqual(startTimes);
                await expect(logo).toHaveAttribute("data-logo-animation", effect);
                await logo.evaluate(async (element) => {
                    const animations = element.getAnimations({ subtree: true });
                    animations.forEach((animation) => animation.pause());
                    await Promise.all(animations.map((animation) => animation.ready));
                    animations.forEach((animation) => { animation.currentTime = 1500; });
                });
                await page.locator(".welcome-logo").evaluate(async (element) => {
                    const animations = element.getAnimations({ subtree: true });
                    animations.forEach((animation) => animation.pause());
                    await Promise.all(animations.map((animation) => animation.ready));
                    animations.forEach((animation) => { animation.currentTime = 1500; });
                });
                const pausedTimes = await logo.evaluate((element) => element.getAnimations({ subtree: true }).map((animation) => animation.currentTime));
                await page.locator(".composer-box").getByRole("textbox").fill("Typing preserves Loading");
                await page.screenshot({ path: test.info().outputPath("loading-light.png"), scale: "css" });
                await page.locator(".rail-lang").click();
                await page.getByRole("button", { name: "Toggle theme", exact: true }).click();
                await expect(loading).toContainText("Loading tasks");
                expect(await logo.evaluate((element) => element.getAnimations({ subtree: true }).map((animation) => animation.currentTime))).toEqual(pausedTimes);
                expect(await logo.evaluate((element) => element.getAnimations({ subtree: true }).every((animation) => animation.playState === "paused"))).toBe(true);
                await application.evaluate(({ BrowserWindow }) => {
                    const window = BrowserWindow.getAllWindows()[0];
                    const [width, height] = window.getMinimumSize();
                    window.setSize(width, height);
                    window.webContents.setZoomFactor(1.25);
                });
                expect(await loading.evaluate((element) => {
                    const bounds = element.getBoundingClientRect();
                    const label = element.querySelector(".loading-label")!.getBoundingClientRect();
                    return label.left >= bounds.left && label.right <= bounds.right && element.scrollWidth <= element.clientWidth;
                })).toBe(true);
                await application.evaluate(({ BrowserWindow }) => BrowserWindow.getAllWindows()[0].webContents.setZoomFactor(1));
                await page.screenshot({ path: test.info().outputPath("loading-dark-minimum.png"), scale: "css" });
                await page.emulateMedia({ reducedMotion: "reduce" });
                await expect(loading.locator("img")).toHaveAttribute("src", "./logo.svg");
                await expect(logo).toHaveCount(0);
                await expect(loading).toContainText("Loading tasks");
                expect(await loading.evaluate((element) => element.getAnimations({ subtree: true }).length)).toBe(0);
                await page.emulateMedia({ reducedMotion: "no-preference" });
                await expect(logo).toHaveAttribute("data-logo-animation", effect);
                await expect.poll(() => logo.evaluate((element) => element.getAnimations({ subtree: true }).length)).toBeGreaterThan(0);
            }
            await logo.evaluate((element) => element.getAnimations({ subtree: true }).forEach((animation) => animation.finish()));
            await expect.poll(() => logo.evaluate((element) => element.getAnimations({ subtree: true }).every((animation) => animation.playState === "running"))).toBe(true);
            await expect(logo).toHaveAttribute("data-logo-animation", effect);
            const lastEffect = index === LOGO_ANIMATION_IDS.length - 1;
            if (lastEffect) taskItems = [task];
            releaseTasks();
            await expect(loading).toHaveCount(0);
            if (!lastEffect) await expect(page.locator(".task-nav .empty-drawer")).toBeVisible();
        }
        await expect(page.locator(".task-nav .task-row")).toHaveCount(1);
        const releaseRefresh = hold(tasksPath);
        await page.waitForRequest((request) => new URL(request.url()).pathname === tasksPath, { timeout: 8000 });
        await expect(page.locator(".task-nav .task-row")).toHaveCount(1);
        await expect(loading).toHaveCount(0);
        releaseRefresh();

        if (await page.locator("html").getAttribute("lang") !== "en-US") await page.locator(".rail-lang").click();
        await expect(page.locator("html")).toHaveAttribute("lang", "en-US");
        await page.locator(".task-row").filter({ hasText: task.title }).click();
        const releaseArtifacts = hold(artifactsPath);
        await page.locator(".drawer-toggle-btn").click();
        const drawerLoading = page.locator(".drawer .loading");
        await expect(drawerLoading).toBeVisible();
        expect(await drawerLoading.locator(".loading-logo").evaluate((element) => element.getBoundingClientRect().width)).toBe(64);
        releaseArtifacts();
        await expect(drawerLoading).toHaveCount(0);
        await expect(page.locator(".drawer .change-card")).toHaveCount(3);
        const releaseReport = hold(`${artifactsPath}/report`);
        await page.getByRole("button", { name: "Preview: Ready report", exact: true }).click();
        await expect(drawerLoading).toBeVisible();
        expect(await drawerLoading.locator(".loading-logo").evaluate((element) => element.getBoundingClientRect().width)).toBe(32);
        releaseReport();
        await expect(page.locator(".drawer").getByRole("heading", { name: "Ready content" })).toBeVisible();
        await expect(drawerLoading).toHaveCount(0);
        const releaseFailed = hold(`${artifactsPath}/failed`);
        await page.getByRole("button", { name: "Preview: Failed report", exact: true }).click();
        await expect(drawerLoading).toBeVisible();
        releaseFailed();
        await expect(drawerLoading).toHaveCount(0);
        await expect(page.locator(".drawer .change-card").filter({ hasText: "Failed report" }).getByRole("status")).toBeVisible();
        const releaseCancelled = hold(`${artifactsPath}/cancelled`);
        const cancelPreview = page.getByRole("button", { name: "Preview: Cancelled report", exact: true });
        await cancelPreview.click();
        await expect(drawerLoading).toBeVisible();
        await cancelPreview.click();
        await expect(drawerLoading).toHaveCount(0);
        releaseCancelled();
        await page.clock.setFixedTime(new Date(Date.now() + 16000));
        const releaseArtifactRefresh = hold(artifactsPath);
        await page.locator(".drawer-toggle-btn").click();
        await expect(page.locator(".drawer-toggle-btn")).not.toHaveClass(/active/);
        const artifactRefreshRequest = page.waitForRequest((request) => new URL(request.url()).pathname === artifactsPath);
        await page.locator(".drawer-toggle-btn").click();
        await artifactRefreshRequest;
        await expect(page.locator(".drawer .change-card")).toHaveCount(3);
        await expect(drawerLoading).toHaveCount(0);
        artifacts = [];
        releaseArtifactRefresh();
        await expect(page.locator(".drawer .empty-drawer")).toBeVisible();

        const releaseRuns = hold("/api/schedules/runs");
        await page.getByRole("button", { name: "Scheduled Tasks", exact: true }).click();
        await page.getByRole("button", { name: "Run History", exact: true }).click();
        const runLoading = page.locator(".page-container .loading");
        await expect(runLoading).toBeVisible();
        expect(await runLoading.locator(".loading-logo").evaluate((element) => element.getBoundingClientRect().width)).toBe(64);
        await page.getByRole("button", { name: "Home", exact: true }).click();
        await expect(page.locator(".loading")).toHaveCount(0);
        releaseRuns();
        await page.getByRole("button", { name: "Scheduled Tasks", exact: true }).click();
        await expect(page.locator(".page-container .empty-drawer")).toBeVisible();
        await expect(page.locator(".loading")).toHaveCount(0);
        expect(await page.evaluate(() => document.getAnimations().filter((animation) =>
            animation instanceof CSSAnimation && /^a\d+[a-z0-9]*k$/.test(animation.animationName)).length)).toBe(0);
        expect(pageErrors).toEqual([]);
    } finally {
        releases.forEach((release) => release());
        await application?.close();
        await rm(directory, { recursive: true, force: true });
    }
});

test("task history pagination keeps the open conversation", async () => {
    const directory = await mkdtemp(join(tmpdir(), "peonyai-task-pagination-"));
    const environment = Object.fromEntries(Object.entries(process.env).filter(([key, value]) =>
        value !== undefined && !["ELECTRON_RUN_AS_NODE", "ELECTRON_RENDERER_URL"].includes(key),
    )) as Record<string, string>;
    const hostUrl = "https://peonyai-pagination.example";
    let releaseTaskDetail: (() => void) | undefined;
    const taskDetailGate = new Promise<void>((resolve) => { releaseTaskDetail = resolve; });
    let application: Awaited<ReturnType<typeof _electron.launch>> | undefined;
    try {
        application = await _electron.launch({
            args: [fileURLToPath(new URL("../out/main/index.js", import.meta.url))],
            env: { ...environment, PEONYAI_HOST_URL: hostUrl, PEONYAI_HOST_TOKEN: "test-token", PEONYAI_DESKTOP_DATA_DIR: directory },
        });
        const page = await application.firstWindow();
        page.setDefaultTimeout(5000);
        await page.addInitScript(() => { Math.random = () => 0; });
        await page.emulateMedia({ reducedMotion: "no-preference" });
        const pageErrors: string[] = [];
        page.on("pageerror", (error) => pageErrors.push(error.message));
        const timestamp = new Date().toISOString();
        const tasks: TaskRecord[] = Array.from({ length: 21 }, (_, index) => ({
            id: `history-${index + 1}`, title: `History ${index + 1}`, folderId: "folder", agentId: "peony",
            status: "completed", executionMode: "PlanOnly", externalSessionId: null, createdAt: timestamp, updatedAt: timestamp,
        }));
        const headers = { "Access-Control-Allow-Origin": "*", "Access-Control-Allow-Headers": "X-PeonyAI-Token, Content-Type" };
        const pageRequests: Array<{ pageNumber: number; pageSize: number }> = [];
        let pinOrder = 0;
        let rejectDelete = true;
        let fullTaskListRequests = 0;
        let conversationRequests = 0;
        let createdPrompt: string | undefined;
        await page.route(`${hostUrl}/**`, async (route) => {
            const request = route.request();
            const { pathname, searchParams } = new URL(request.url());
            let body: unknown = [];
            if (pathname === "/health") body = { status: "ok" };
            if (pathname === "/api/agents") body = { adapters: [], userDefinedAgents: [] };
            if (pathname === "/api/folders") body = [{ id: "folder", name: "Workspace", path: directory }];
            if (pathname === "/api/settings/workspace") body = { defaultFolderId: "folder", defaultFolderName: "Workspace", defaultFolderPath: directory };
            if (pathname === "/api/tasks/page") {
                const pageNumber = Number(searchParams.get("pageNumber"));
                const pageSize = Number(searchParams.get("pageSize"));
                pageRequests.push({ pageNumber, pageSize });
                const ordered = tasks.toSorted((first, second) => (second.pinOrder ?? 0) - (first.pinOrder ?? 0));
                body = {
                    items: ordered.slice((pageNumber - 1) * pageSize, pageNumber * pageSize),
                    pageNumber,
                    totalPages: Math.ceil(tasks.length / pageSize),
                };
            }
            const action = /^\/api\/tasks\/([^/]+)(?:\/(title|pin))?$/.exec(pathname);
            const index = action ? tasks.findIndex((item) => item.id === action[1]) : -1;
            if (index >= 0 && action && (request.method() === "PUT" || request.method() === "DELETE")) {
                if (action[2] === "title") tasks[index].title = (request.postDataJSON() as { title: string }).title;
                if (action[2] === "pin") tasks[index].pinOrder = (request.postDataJSON() as { pinned: boolean }).pinned ? ++pinOrder : null;
                if (request.method() === "DELETE") {
                    if (rejectDelete) {
                        rejectDelete = false;
                        await route.fulfill({ status: 409, headers, json: { code: "task.delete_unavailable", title: "Conflict" } });
                        return;
                    }
                    tasks.splice(index, 1);
                }
                await route.fulfill({ status: 204, headers });
                return;
            }
            if (pathname === "/api/tasks" && request.method() === "GET") fullTaskListRequests++;
            if (pathname === "/api/tasks" && request.method() === "POST") {
                createdPrompt = (request.postDataJSON() as { prompt: string }).prompt;
                const created = { ...tasks[0], id: "created-task", title: createdPrompt };
                tasks.unshift(created);
                body = created;
            }
            const task = tasks.find((item) => pathname === `/api/tasks/${item.id}`);
            if (task?.id === "history-1") await taskDetailGate;
            if (task) body = task;
            if (pathname.endsWith("/events")) {
                if (pathname === "/api/tasks/history-1/events") conversationRequests++;
                const content = pathname === "/api/tasks/created-task/events" ? createdPrompt : "Saved first conversation";
                await route.fulfill({
                    headers,
                    contentType: "text/event-stream",
                    body: `id: 1\nevent: UserMessageEvent\ndata: ${JSON.stringify({ content })}\n\nid: 2\nevent: RunCompletedEvent\ndata: {}\n\n`,
                });
                return;
            }
            await route.fulfill({ headers, json: body });
        });
        await page.reload();

        const railLogo = page.locator(".rail-brand img");
        await expect(railLogo).toHaveAttribute("src", "./logo.svg");
        expect(await railLogo.evaluate(async (image: HTMLImageElement) => {
            await image.decode();
            return image.naturalWidth;
        })).toBe(1024);
        await expect(page.locator("img.welcome-logo")).toHaveAttribute("src", "./logo.svg");
        const logo = page.locator(".welcome-logo[data-logo-animation]");
        await expect(logo).toHaveAttribute("data-logo-animation", "01");
        const timing = await logo.evaluate((element) => element.getAnimations({ subtree: true })
            .map((animation) => animation.effect?.getComputedTiming().endTime));
        expect(timing.length).toBeGreaterThan(0);
        expect(timing.every((duration) => duration === 2800)).toBe(true);
        await expect(logo).toHaveAttribute("data-logo-animation", "04");

        const startTimes = await logo.evaluate((element) => element.getAnimations({ subtree: true }).map((animation) => animation.startTime));
        await page.locator(".composer-box").getByRole("textbox").fill("Draft does not restart the logo");
        await expect(logo).toHaveAttribute("data-logo-animation", "04");
        expect(await logo.evaluate((element) => element.getAnimations({ subtree: true }).map((animation) => animation.startTime))).toEqual(startTimes);
        await page.locator(".composer-box").getByRole("textbox").fill("");
        await page.emulateMedia({ reducedMotion: "reduce" });
        await expect(page.locator(".welcome-logo")).toHaveAttribute("src", "./logo.svg");
        await expect(logo).toHaveCount(0);
        expect(await page.locator(".welcome-view").evaluate((element) => element.getAnimations({ subtree: true }).length)).toBe(0);
        await page.emulateMedia({ reducedMotion: "no-preference" });
        await expect(logo).toHaveCount(1);
        for (const [target, effect] of LOGO_ANIMATION_IDS.entries()) {
            const selected = LOGO_ANIMATION_IDS.indexOf(await logo.getAttribute("data-logo-animation") ?? "");
            if (selected !== target) {
                const candidate = target > selected ? target - 1 : target;
                await logo.evaluate((element, random) => {
                    Math.random = () => random;
                    element.getAnimations({ subtree: true }).forEach((animation) => animation.finish());
                }, (candidate + 0.5) / (LOGO_ANIMATION_IDS.length - 1));
                await expect(logo).toHaveAttribute("data-logo-animation", effect);
            }
            await expect(logo.locator('image[href^="data:image/png;base64,"]')).toHaveCount(3);
            const timings = await logo.evaluate((element) => element.getAnimations({ subtree: true })
                .map((animation) => animation.effect?.getComputedTiming()));
            expect(timings.length).toBeGreaterThan(0);
            expect(timings.every((value) => value && Number.isFinite(value.endTime) && value.iterations === 1)).toBe(true);
            if (effect === "33") {
                await expect(logo.locator("svg > g")).toHaveCSS("opacity", "0.8");
                expect(await logo.locator(".a33o").evaluateAll((paths) => paths.map((path) => getComputedStyle(path).strokeWidth)))
                    .toEqual(["10px", "10px", "10px"]);
            }
        }
        await logo.evaluate((element) => element.getAnimations({ subtree: true }).forEach((animation) => { animation.currentTime = 2500; }));
        await page.screenshot({ path: test.info().outputPath("logo-light.png"), scale: "css" });

        const rows = page.locator(".task-nav .task-row");
        const pager = page.getByRole("navigation", { name: "任务分页" });
        await expect(rows).toHaveCount(20);
        await expect(pager).toContainText("第 1 / 2 页");
        await expect(pager.getByRole("button", { name: "上一页" })).toBeDisabled();
        await rows.getByText("History 1", { exact: true }).click();
        await expect(page.getByText("Saved first conversation", { exact: true })).toBeVisible();
        await expect(page.locator(".welcome-logo")).toHaveCount(0);
        expect(await page.evaluate(() => document.getAnimations().filter((animation) =>
            animation instanceof CSSAnimation && /^a\d+[a-z0-9]*k$/.test(animation.animationName)).length)).toBe(0);
        const initialConversationRequests = conversationRequests;

        await pager.getByRole("button", { name: "下一页" }).click();
        await expect(pager).toContainText("第 2 / 2 页");
        await expect(rows).toHaveCount(1);
        await expect(rows).toContainText("History 21");
        await expect(pager.getByRole("button", { name: "下一页" })).toBeDisabled();
        await expect(page.getByRole("heading", { name: "History 1", exact: true })).toBeVisible();
        await expect(page.getByText("Saved first conversation", { exact: true })).toBeVisible();
        expect(conversationRequests).toBe(initialConversationRequests);
        releaseTaskDetail?.();

        await page.getByRole("button", { name: "新建任务", exact: false }).click();
        await expect(page.locator("img.welcome-logo")).toHaveAttribute("src", "./logo.svg");
        await expect(logo).toHaveCount(1);
        expect(await logo.evaluate((element) => element.getAnimations({ subtree: true }).length)).toBeGreaterThan(0);
        await page.locator(".composer-box").getByRole("textbox").fill("New pagination task");
        await page.locator(".composer-box .send-btn").click();
        await expect(pager).toContainText("第 1 / 2 页");
        await expect(rows).toHaveCount(20);
        await expect(rows.first()).toContainText("New pagination task");
        await expect(page.getByRole("heading", { name: "New pagination task", exact: true })).toBeVisible();

        await page.locator(".rail-lang").click();
        await page.getByRole("button", { name: "Toggle theme", exact: true }).click();
        await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
        await application.evaluate(({ BrowserWindow }) => {
            const window = BrowserWindow.getAllWindows()[0];
            const [width, height] = window.getMinimumSize();
            window.setSize(width, height);
            window.webContents.setZoomFactor(1.25);
        });
        const englishPager = page.getByRole("navigation", { name: "Task pagination" });
        await expect(englishPager).toContainText("Page 1 of 2");
        await englishPager.getByRole("button", { name: "Next page" }).click();
        await expect(englishPager).toContainText("Page 2 of 2");
        await expect(rows.locator(".task-row-title")).toHaveText(["History 20", "History 21"]);
        const rowActions = (title: string) => page.locator(".task-row-container").filter({ has: page.getByText(title, { exact: true }) })
            .getByRole("button", { name: "Conversation actions" });
        const menu = page.locator(".task-action-menu:popover-open");
        await rowActions("History 21").press("Enter");
        await expect(menu).toBeVisible();
        const menuBounds = await menu.boundingBox();
        const triggerBounds = await rowActions("History 21").boundingBox();
        expect(menuBounds).not.toBeNull();
        expect(triggerBounds).not.toBeNull();
        expect(Math.abs(menuBounds!.x + menuBounds!.width - triggerBounds!.x - triggerBounds!.width)).toBeLessThan(12);
        await page.keyboard.press("Escape");
        await expect(menu).toHaveCount(0);
        await rows.filter({ hasText: "History 21" }).click({ button: "right" });
        await expect(menu).toBeVisible();
        await expect(page.getByRole("heading", { name: "New pagination task", exact: true })).toBeVisible();
        await menu.getByRole("button", { name: "Pin", exact: true }).click();
        await expect(englishPager).toContainText("Page 1 of 2");
        await expect(rows.first()).toContainText("History 21");
        await expect(page.getByRole("heading", { name: "New pagination task", exact: true })).toBeVisible();
        await rowActions("History 1").press("Enter");
        await menu.getByRole("button", { name: "Pin", exact: true }).click();
        await expect(rows.locator(".task-row-title").first()).toHaveText("History 1");
        await rowActions("History 1").press("Enter");
        await menu.getByRole("button", { name: "Unpin", exact: true }).click();
        await expect(rows.first()).toContainText("History 21");
        await rowActions("History 21").press("Enter");
        await menu.getByRole("button", { name: "Rename conversation" }).click();
        const rename = page.getByRole("dialog", { name: "Rename conversation" });
        const renameInput = rename.getByRole("textbox", { name: "Conversation name" });
        await expect(renameInput).toHaveClass("form-input");
        await renameInput.fill("  Renamed conversation  ");
        await rename.getByRole("button", { name: "Save" }).click();
        await expect(rows.first()).toContainText("Renamed conversation");
        await rows.first().click();
        await rowActions("Renamed conversation").press("Enter");
        await menu.getByRole("button", { name: "Delete conversation" }).click();
        const deletion = page.getByRole("dialog", { name: "Delete conversation" });
        await deletion.getByRole("button", { name: "Cancel", exact: true }).click();
        await expect(rows.first()).toContainText("Renamed conversation");
        await rowActions("Renamed conversation").press("Enter");
        await menu.getByRole("button", { name: "Delete conversation" }).click();
        await deletion.getByRole("button", { name: "Delete", exact: true }).click();
        await expect(deletion.getByRole("alert")).toBeVisible();
        await expect(rows.first()).toContainText("Renamed conversation");
        await deletion.getByRole("button", { name: "Delete", exact: true }).click();
        await expect(deletion).toHaveCount(0);
        await expect(rows.getByText("Renamed conversation", { exact: true })).toHaveCount(0);
        await expect(page.locator(".welcome-logo")).toHaveCount(1);
        expect(pageRequests).toEqual(expect.arrayContaining([{ pageNumber: 1, pageSize: 20 }, { pageNumber: 2, pageSize: 20 }]));
        expect(pageRequests.every(({ pageSize }) => pageSize === 20)).toBe(true);
        expect(fullTaskListRequests).toBe(0);
        expect(pageErrors).toEqual([]);
        await page.getByRole("button", { name: "New task", exact: false }).click();
        await expect(logo).toHaveCount(1);
        const bounds = await page.locator(".welcome-logo").boundingBox();
        expect(bounds?.width).toBe(96);
        expect(bounds?.height).toBe(96);
        await logo.evaluate((element) => element.getAnimations({ subtree: true }).forEach((animation) => { animation.currentTime = 2500; }));
        await application.evaluate(({ BrowserWindow }) => BrowserWindow.getAllWindows()[0].webContents.setZoomFactor(1));
        await page.screenshot({ path: test.info().outputPath("logo-dark-minimum.png"), scale: "css" });
    } finally {
        releaseTaskDetail?.();
        await application?.close();
        await rm(directory, { recursive: true, force: true });
    }
});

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
        let cancelled = false;
        let toolFinished = false;
        let stopRequests = 0;
        let finishStop: (() => void) | undefined;
        const stopResponse = new Promise<void>((resolve) => { finishStop = resolve; });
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
            if (path === "/api/tasks/markdown-task/cancel" && route.request().method() === "POST") {
                stopRequests += 1;
                await stopResponse;
                cancelled = true;
                await route.fulfill({ headers, json: { cancelled: true } });
                return;
            }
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
                const event = (seq: number, type: string, payload: object) => `id: ${seq}\nevent: ${type}\ndata: ${JSON.stringify(payload)}\n\n`;
                const body =
                    (completed ? "" : 'id: 1\nevent: UserMessageEvent\ndata: {"content":"Markdown preview"}\n\n') +
                    `id: 2\nevent: StepUpdatedEvent\ndata: ${JSON.stringify({ stepId: "peony-prepare", summary: "Peony Agent（Test Provider · test-model）", detail: "Folder: Workspace", completed: true })}\n\n` +
                    `id: 3\nevent: StepUpdatedEvent\ndata: ${JSON.stringify({ stepId: "inspect-workspace", summary: "Workspace inspected", completed: true })}\n\n` +
                    `id: 4\nevent: TextDeltaEvent\ndata: ${JSON.stringify({ delta: content })}\n\n` +
                    event(5, "StepUpdatedEvent", { stepId: "tool-test", summary: "Read workspace", detail: "Workspace folder", toolStatus: "in_progress" }) +
                    event(6, "RunTodoUpdatedEvent", { items: [{ content: "Check workspace", status: "in_progress" }] }) +
                    (toolFinished ? event(7, "StepUpdatedEvent", { stepId: "tool-test", toolStatus: "completed" }) +
                        event(8, "RunTodoUpdatedEvent", { items: [{ content: "Check workspace", status: "completed" }] }) +
                        event(9, "StepUpdatedEvent", { stepId: "failed-tool", summary: "Check another file", detail: "Not found", toolStatus: "failed" }) +
                        event(10, "StepUpdatedEvent", { stepId: "list-tool", summary: "List workspace", toolStatus: "completed" }) : "") +
                    (completed
                        ? event(11, "RunCompletedEvent", { timestamp, durationMilliseconds: 2400, modelId: "test-model", totalTokenCount: 0 })
                        : cancelled ? event(11, "RunFailedEvent", { errorCode: "cancelled" }) : "");
                await route.fulfill({
                    headers,
                    contentType: "text/event-stream",
                    body,
                });
                return;
            }
            const task = {
                id: "markdown-task",
                folderId: "folder",
                title: "Markdown preview",
                agentId: "peony",
                executionMode: "PlanOnly",
                status: completed || !cancelled ? "completed" : "cancelled",
                externalSessionId: null,
                createdAt: timestamp,
                updatedAt: timestamp,
            };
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
                "/api/tasks/page": { items: [task], pageNumber: 1, totalPages: 1 },
                "/api/tasks/markdown-task": task,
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
        const response = page.locator(".msg-assistant-body .response-markdown");
        const diagrams = '[data-streamdown="mermaid-block"]';
        const diagramSvg = `${diagrams} svg[aria-roledescription]`;
        const highlighted = 'pre code span[style*="--shiki-dark:"]';
        await expect(response.locator("h1")).toHaveText("Markdown preview");
        await expect(page.locator(".msg-assistant-head")).toHaveCount(0);
        await expect(page.locator(".step-item summary").filter({ hasText: "Workspace inspected" })).toHaveCount(1);
        await expect(page.getByText("Peony Agent（Test Provider · test-model）", { exact: true })).toHaveCount(0);
        const responseActions = page.locator(".msg-response-actions");
        await expect(responseActions).toHaveCount(0);
        await expect(response.locator("pre code").first()).toContainText(
            "const pending = 1;",
        );
        await expect(response.locator(highlighted)).toHaveCount(0);
        await expect(response.locator(diagrams)).toHaveCount(0);
        await expect(response.locator("pre code").last()).toContainText(
            "graph LR; A -->",
        );

        const composer = page.locator(".composer-box");
        await expect(composer.locator(".loading-logo")).toHaveCount(0);
        const executionStatus = page.locator(".stage-inner").getByRole("status").and(page.locator(".msg-response-loading:last-child"));
        const executionLabel = executionStatus.locator(".loading-label");
        await expect(executionLabel).toHaveText("Agent 正在执行......");
        const executionLogo = executionStatus.locator(".loading-logo");
        await expect(executionLogo).toHaveAttribute("data-logo-animation", "37");
        await expect(executionLogo).toHaveAttribute("data-logo-playback", "repeat");
        await expect(executionLogo).toHaveCSS("width", "24px");
        await expect.poll(() => executionLogo.evaluate((logo) => logo.getAnimations({ subtree: true }).map((animation) => animation.playbackRate))).toEqual([2.5]);
        const dots = executionLabel.locator(".msg-response-dots");
        await expect(dots).toHaveCSS("animation-iteration-count", "infinite");
        await expect(dots).toHaveAttribute("aria-hidden", "true");
        const logoBounds = (await executionLogo.boundingBox())!;
        const labelBounds = (await executionLabel.boundingBox())!;
        expect(logoBounds.y + logoBounds.height / 2).toBeCloseTo(labelBounds.y + labelBounds.height / 2, 0);
        await page.emulateMedia({ reducedMotion: "reduce" });
        await expect(executionStatus.locator("img.loading-logo")).toHaveAttribute("src", "./logo.svg");
        await expect(dots).toHaveCSS("animation-name", "none");
        await page.emulateMedia({ reducedMotion: "no-preference" });
        await expect(executionLogo).toHaveAttribute("data-logo-animation", "37");
        const todos = composer.getByRole("region", { name: "Agent 待办" });
        await expect(todos.locator("summary")).toContainText("0/1");
        await todos.locator("summary").press("Enter");
        await expect(todos.getByText("Check workspace")).toBeVisible();
        await todos.getByRole("button", { name: "清除待办显示" }).click();
        await expect(todos).toHaveCount(0);
        const tool = page.locator("details.step-item").filter({ hasText: "Read workspace" });
        await expect(tool).toHaveAttribute("open", "");
        toolFinished = true;
        await expect(todos.locator("summary")).toContainText("1/1");
        await expect(tool).toHaveCount(1);
        await expect(tool).not.toHaveAttribute("open", "");
        await expect(tool.locator(".step-chevron")).toBeVisible();
        const flatTool = page.locator(".step-line").filter({ hasText: "List workspace" });
        await expect(flatTool.locator(".step-chevron")).toHaveCount(0);
        const detailStatus = await tool.locator(".step-status").boundingBox();
        const flatStatus = await flatTool.locator(".step-status").boundingBox();
        expect(detailStatus!.x + detailStatus!.width).toBeCloseTo(flatStatus!.x + flatStatus!.width, 0);
        await tool.locator("summary").click();
        await expect(tool.getByText("Workspace folder")).toBeVisible();
        await expect(page.getByText("Not found", { exact: true })).toBeVisible();
        const draft = composer.getByRole("textbox");
        await draft.fill("保留这条草稿");
        const stop = composer.getByRole("button", { name: "停止", exact: true });
        await stop.click();
        try {
            await expect(stop).toBeDisabled();
            await expect(executionLabel).toHaveText("正在停止......");
            await expect.poll(() => stopRequests).toBe(1);
        } finally {
            finishStop?.();
        }
        await expect(composer.getByRole("button", { name: "发送", exact: true })).toBeEnabled();
        await expect(draft).toHaveValue("保留这条草稿");
        await expect(stop).toHaveCount(0);
        await expect(executionStatus).toHaveCount(0);
        await expect(page.locator(".run-summary")).toHaveCount(0);

        completed = true;
        await page.reload();
        await page.locator(".task-row").click();
        const summary = page.locator(".run-summary");
        await expect(summary.locator("time")).toHaveAttribute("datetime", timestamp);
        await expect(summary).toContainText("test-model");
        await expect(summary.locator("dd").last()).toHaveText("0");
        await expect(executionStatus).toHaveCount(0);
        await expect(responseActions.getByRole("button")).toHaveCount(3);
        await expect(responseActions.getByRole("button", { name: "复制回复" })).toBeEnabled();
        await expect(responseActions.getByRole("button", { name: "赞", exact: true })).toBeEnabled();
        await expect(responseActions.getByRole("button", { name: "踩", exact: true })).toBeEnabled();
        await expect(response).toHaveCSS("font-size", "14px");
        await expect(response).toHaveCSS("line-height", "24.08px");
        await expect(response.locator("h1")).toHaveCSS("font-size", "26.25px");
        await expect(response.locator("h1")).toHaveCSS(
            "border-bottom-width",
            "0px",
        );
        await expect(response.locator("p").first()).toHaveCSS(
            "margin-bottom",
            "14px",
        );
        await expect(response.locator("blockquote")).toHaveCSS(
            "border-left-width",
            "4px",
        );
        await expect(response.locator('[data-streamdown="strong"]')).toHaveText("bold");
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
        const keyword = response.locator(highlighted)
            .filter({ hasText: /^const$/ }).first();
        await expect(keyword).toHaveText("const");
        const lightKeywordColor = await keyword.evaluate(
            (element) => getComputedStyle(element).color,
        );
        await expect(
            response
                .locator("pre code")
                .filter({ hasText: "window.markdownCodeUnsafe" }),
        ).toHaveText(
            '<img src="invalid" onerror="window.markdownCodeUnsafe = true">',
        );
        expect(
            await page.evaluate(() =>
                "markdownUnsafe" in globalThis || "markdownCodeUnsafe" in globalThis,
            ),
        ).toBe(false);
        await expect(response.locator(diagramSvg)).toHaveCount(1);
        await expect(response.locator(diagramSvg)).toContainText("Start");
        const invalidDiagram = response.locator(diagrams).last();
        await expect(invalidDiagram.getByText(/^Mermaid Error:/)).toBeVisible();
        await invalidDiagram.getByText("Show Code", { exact: true }).click();
        await expect(invalidDiagram.getByText("not a valid diagram", { exact: true }))
            .toBeVisible();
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

        const codeBlocks = response.locator('[data-streamdown="code-block"]');
        await expect(codeBlocks).toHaveCount(5);
        await expect(codeBlocks.getByRole("button", { name: "Copy Code" }))
            .toHaveCount(5);
        await response.locator(diagrams).first()
            .getByRole("button", { name: "View fullscreen" }).click();
        const fullScreenDiagram = page.getByRole("dialog", { name: "View fullscreen" });
        await expect(fullScreenDiagram).toBeVisible();
        await page.keyboard.press("Escape");
        await expect(fullScreenDiagram).not.toBeVisible();

        const longBlock = codeBlocks.filter({ hasText: "const line1 = 1;" });
        await expect(longBlock.locator("pre code")).toContainText(
            "const line40 = 40;",
        );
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
        await longBlock.getByRole("button", { name: "Copy Code" }).click();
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
                `${Array.from(
                    { length: 40 },
                    (_, index) => `const line${index + 1} = ${index + 1};`,
                ).join("\n")}\n`,
            );
        await invalidDiagram.getByRole("button", { name: "Copy Code" }).click();
        await expect.poll(() => page.evaluate(() => Reflect.get(globalThis, "markdownCopied")))
            .toBe("not a valid diagram\n");
        await expect(response).toHaveCSS(
            "background-color",
            "rgba(0, 0, 0, 0)",
        );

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
                const tableScroll = body.querySelector("table")!.parentElement!;
                const stage = document.querySelector(".stage-scroll")!;
                return {
                    rootOverflow:
                        document.documentElement.scrollWidth > innerWidth,
                    stageOverflow: stage.scrollWidth > stage.clientWidth,
                    scrollbarWidth:
                        stage.getBoundingClientRect().width - stage.clientWidth,
                    codeScrolls: code.scrollWidth > code.clientWidth,
                    tableScrolls: getComputedStyle(tableScroll).overflowX === "auto" &&
                        tableScroll.scrollWidth > tableScroll.clientWidth,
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
            await expect(response.locator(diagramSvg)).toHaveCount(1);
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
            await expect(response.locator(diagramSvg)).toHaveCount(1);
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
        await expect(response.first().locator(highlighted).first()).toBeVisible();
        await expect(response.last().locator(highlighted)).toHaveCount(0);
        await expect(response.last().locator(diagrams)).toHaveCount(0);
        await expect(response.last().locator("pre code")).toContainText("A[Start] --> B[Done]");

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
        await expect(response.last().locator(diagramSvg)).toHaveCount(1);
        await expect(responseActions.first().getByRole("button", { name: "重新生成" })).toHaveCount(0);
        await expect(responseActions.last().getByRole("button", { name: "重新生成" })).toBeEnabled();
        await expect(page.getByText(/^(First|Second) preparation$/)).toHaveCount(0);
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
        await expect(response.last().locator(diagramSvg)).toHaveCount(1);
    } finally {
        await application?.close();
        await rm(directory, { recursive: true, force: true });
    }
});
