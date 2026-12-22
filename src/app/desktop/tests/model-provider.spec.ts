import { test, expect, _electron } from "@playwright/test";
import { execFileSync, spawn } from "node:child_process";
import { randomBytes } from "node:crypto";
import { existsSync } from "node:fs";
import { mkdtemp, readFile, rm, writeFile } from "node:fs/promises";
import { createServer } from "node:net";
import { tmpdir } from "node:os";
import { resolve, join } from "node:path";
import { once } from "node:events";
import { fileURLToPath, pathToFileURL } from "node:url";

for (const migrationFails of [false, true]) {
    test(`embedded host ${migrationFails ? "keeps the window open and retries after a migration failure" : "uses a free port and reconnects after its process exits"}`, async () => {
        test.setTimeout(90_000);
        const directory = await mkdtemp(join(tmpdir(), "peonyai-startup-e2e-"));
        const desktopDirectory = fileURLToPath(new URL("../", import.meta.url));
        const apiStarted = join(directory, "api-started");
        const bootstrap = join(directory, "bootstrap.mjs");
        await writeFile(
            bootstrap,
            `import { app, safeStorage } from "electron";
import childProcess from "node:child_process";
import { writeFileSync } from "node:fs";
import { syncBuiltinESMExports } from "node:module";
safeStorage.isEncryptionAvailable = () => { throw new Error("An empty profile must not access secure storage."); };
const originalSpawn = childProcess.spawn;
childProcess.spawn = (...args) => {
    const child = originalSpawn(...args);
    if (String(args[0]).includes("PeonyAI.Api")) {
        writeFileSync(${JSON.stringify(apiStarted)}, String(child.pid));
    }
    return child;
};
syncBuiltinESMExports();
app.setPath("userData", ${JSON.stringify(directory)});
Object.defineProperty(app, "isPackaged", { value: true });
Object.defineProperty(process, "resourcesPath", { value: ${JSON.stringify(join(desktopDirectory, "resources"))} });
await import(${JSON.stringify(pathToFileURL(join(desktopDirectory, "out/main/index.js")).href)});
`,
        );
        const environment = Object.fromEntries(
            Object.entries(process.env).filter(
                ([key, value]) =>
                    value !== undefined &&
                    key !== "ELECTRON_RUN_AS_NODE" &&
                    key !== "ELECTRON_RENDERER_URL",
            ),
        ) as Record<string, string>;
        let application:
            | Awaited<ReturnType<typeof _electron.launch>>
            | undefined;
        const occupiedPort = createServer((socket) => socket.destroy());
        try {
            await new Promise<void>((resolvePort, reject) => {
                occupiedPort.once("error", (error: NodeJS.ErrnoException) => {
                    if (error.code === "EADDRINUSE") resolvePort();
                    else reject(error);
                });
                occupiedPort.listen(19900, "127.0.0.1", resolvePort);
            });
            application = await _electron.launch({
                args: [bootstrap],
                env: {
                    ...environment,
                    PEONYAI_DATABASE_PROVIDER: migrationFails ? "Unsupported" : "Sqlite",
                    PEONYAI_DATABASE_CONNECTION_STRING: "",
                },
            });
            const page = await application.firstWindow();
            await expect(page).toHaveURL("peonyai://desktop/index.html");
            expect(await page.evaluate(() => window.peonyai!.loadAllSecrets())).toEqual({});
            const notice = page.locator(".notice-bar");
            const retry = notice.getByRole("button", { name: "重试", exact: true });
            const diagnostics = notice.getByRole("button", { name: "查看诊断", exact: true });
            if (migrationFails) {
                await expect(notice).toContainText("后端服务启动失败", { timeout: 20_000 });
                await expect(retry).toHaveCSS("height", "28px");
                expect(existsSync(apiStarted)).toBe(false);
                expect(existsSync(join(directory, "peonyai.db"))).toBe(false);
                await diagnostics.focus();
                await page.keyboard.press("Enter");
                await expect(page.getByText("无法准备本地数据库，后台尚未启动。")).toBeVisible();
                await application.evaluate(() => {
                    process.env.PEONYAI_DATABASE_PROVIDER = "Sqlite";
                });
                await retry.click();
                await expect(page.getByText("后端服务已连接", { exact: true })).toBeVisible({ timeout: 30_000 });
                await expect(page.getByRole("heading", { name: "后端服务", exact: true })).toBeVisible();
                const checkConnection = page.getByRole("button", { name: "检测连接", exact: true });
                const checkResult = page.waitForResponse("**/health");
                await checkConnection.click();
                expect((await checkResult).ok()).toBe(true);
                await expect(checkConnection).toBeEnabled();
                await page.getByRole("button", { name: "主页", exact: true }).click();
            }
            expect(await application.evaluate(({ app }) => app.getPath("userData"))).toBe(directory);
            await expect(page.locator(".pill-btn").filter({ has: page.locator(".agent-dot") }))
                .toHaveText("Peony Agent", { timeout: 30_000 });
            await expect(notice).toHaveCount(0);
            expect(existsSync(join(directory, "peonyai.db"))).toBe(true);
            const port = await page.evaluate(async () => {
                const connection = await window.peonyai!.getHostConnection();
                return Number(new URL(connection!.baseUrl).port);
            });
            expect(port).toBeGreaterThan(0);
            expect(port).not.toBe(19900);

            if (!migrationFails) {
                const agentsUrl = `http://127.0.0.1:${port}/api/agents`;
                for (const [origin, allowedOrigin] of [
                    ["peonyai://desktop", "peonyai://desktop"],
                    ["null", null],
                    ["https://example.com", null],
                ] as const) {
                    const preflight = await fetch(agentsUrl, {
                        method: "OPTIONS",
                        headers: {
                            Origin: origin,
                            "Access-Control-Request-Method": "GET",
                            "Access-Control-Request-Headers": "X-PeonyAI-Token",
                        },
                    });
                    expect(preflight.headers.get("Access-Control-Allow-Origin")).toBe(allowedOrigin);
                }
                expect(await page.evaluate(async (url) => (await fetch(url)).status, agentsUrl)).toBe(401);

                const firstPid = Number(await readFile(apiStarted, "utf8"));
                process.kill(firstPid, "SIGTERM");
                await expect(notice).toContainText("后端服务连接已断开", { timeout: 15_000 });
                await page.getByRole("button", { name: "技能和工具", exact: true }).click();
                await expect(notice).toHaveCount(1);
                await expect(notice.getByRole("button", { name: "关闭提示" })).toHaveCount(0);
                await application.evaluate(({ BrowserWindow }) => {
                    const window = BrowserWindow.getAllWindows()[0];
                    const [width, height] = window.getMinimumSize();
                    window.setSize(width, height);
                });
                await page.getByRole("button", { name: "切换深浅模式" }).click();
                await page.getByRole("button", { name: "切换为英语" }).click();
                await expect(notice).toContainText("The backend service is disconnected");
                await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
                const noticeBounds = await notice.boundingBox();
                const contentBounds = await page.locator(".app-surface").boundingBox();
                expect(noticeBounds!.y + noticeBounds!.height).toBeLessThanOrEqual(contentBounds!.y);
                await page.getByRole("button", { name: "Switch to Simplified Chinese" }).click();
                await expect(diagnostics).toHaveCSS("height", "28px");
                await diagnostics.click();
                await expect(page.getByText("后端服务已退出。", { exact: true })).toBeVisible();
                await retry.click();
                await expect(page.getByText("后端服务已连接", { exact: true })).toBeVisible({ timeout: 30_000 });
                await expect(notice).toHaveCount(0);
                expect(Number(await readFile(apiStarted, "utf8"))).not.toBe(firstPid);

                const folderStatus = await page.evaluate(async (path) => {
                    const connection = await window.peonyai!.getHostConnection();
                    const response = await fetch(`${connection!.baseUrl}/api/folders`, {
                        method: "POST",
                        headers: { "Content-Type": "application/json", "X-PeonyAI-Token": connection!.token! },
                        body: JSON.stringify({ path, name: "Packaged test workspace" }),
                    });
                    return response.status;
                }, directory);
                expect(folderStatus).toBe(201);
                await page.getByRole("button", { name: "定时任务", exact: true }).click();
                await page.getByRole("button", { name: "+ 添加定时任务", exact: true }).click();
                await page.getByLabel("任务名称", { exact: true }).fill("Packaged interval");
                await page.locator(".form-textarea").fill("Prepare a test report");
                await page.getByLabel("重复方式").selectOption("Interval");
                await page.getByLabel("起算日期").fill("2027-01-08");
                await page.getByLabel("起算时间").fill("08:20");
                await page.getByLabel("间隔", { exact: true }).fill("48");
                await page.getByLabel("间隔单位").selectOption("hours");
                const saved = page.waitForResponse((response) => new URL(response.url()).pathname === "/api/schedules" && response.request().method() === "POST");
                await page.getByRole("button", { name: "保存", exact: true }).click();
                const response = await saved;
                expect(response.status()).toBe(200);
                expect((await response.json()).trigger.intervalMinutes).toBe(2880);
                await page.reload();
                await page.getByRole("button", { name: "定时任务", exact: true }).click();
                const schedule = page.locator(".schedule-card").filter({ hasText: "Packaged interval" });
                await schedule.getByRole("button", { name: "编辑", exact: true }).click();
                const interval = Number(await page.getByLabel("间隔", { exact: true }).inputValue());
                const unit = await page.getByLabel("间隔单位").inputValue();
                const minutesPerUnit: Record<string, number> = { minutes: 1, hours: 60, days: 1440 };
                expect(interval * minutesPerUnit[unit]).toBe(2880);
            }

            await page.getByRole("button", { name: "设置", exact: true }).click();
            await page.getByRole("button", { name: "智能体", exact: true }).click();
            const peony = page.locator(".agent-card").filter({
                has: page.getByRole("heading", { name: "Peony Agent", exact: true }),
            });
            await peony.getByRole("button", { name: "编辑", exact: true }).click();
            await expect(page.locator(".studio-form textarea")).toHaveValue(/工作原则/);
        } finally {
            await application?.close().catch(() => undefined);
            if (occupiedPort.listening) await new Promise<void>((resolvePort) => occupiedPort.close(() => resolvePort()));
            await rm(directory, {
                recursive: true,
                force: true,
                maxRetries: 5,
                retryDelay: 100,
            });
        }
    });
}

test("model providers and default agent save, edit and reload through real Electron IPC", async () => {
    test.setTimeout(120_000);
    const directory = await mkdtemp(join(tmpdir(), "peonyai-model-e2e-"));
    const token = randomBytes(24).toString("hex");
    const secret = "peonyai-e2e-not-a-real-credential";
    const desktopDirectory = fileURLToPath(new URL("../", import.meta.url));
    const liveAzureCli = process.env.PEONYAI_E2E_AZURE_CLI === "1";
    const azureEndpoint = liveAzureCli
        ? process.env.PEONYAI_E2E_AZURE_ENDPOINT!
        : "https://peonyai-e2e.openai.azure.com";
    const azureDeployment = liveAzureCli
        ? process.env.PEONYAI_E2E_AZURE_DEPLOYMENT!
        : "test-deployment";
    const azureTenant = liveAzureCli
        ? process.env.PEONYAI_E2E_AZURE_TENANT!
        : "11111111-1111-1111-1111-111111111111";
    const azureSubscription = liveAzureCli
        ? process.env.PEONYAI_E2E_AZURE_SUBSCRIPTION!
        : "33333333-3333-3333-3333-333333333333";
    execFileSync(
        "dotnet",
        [
            resolve(
                desktopDirectory,
                "../../../src/providers/persistence/PeonyAI.Migrator/bin/Release/net11.0/PeonyAI.Migrator.dll",
            ),
        ],
        {
            env: {
                ...process.env,
                PEONYAI_DATA_DIR: directory,
                PEONYAI_DATABASE_PROVIDER: "Sqlite",
                PEONYAI_DATABASE_CONNECTION_STRING: "",
                DOTNET_ENVIRONMENT: "Production",
            },
            timeout: 30_000,
            stdio: "pipe",
        },
    );
    const host = spawn(
        "dotnet",
        [
            resolve(
                desktopDirectory,
                "../../../src/webapi/PeonyAI.Api/bin/Release/net11.0/PeonyAI.Api.dll",
            ),
        ],
        {
            env: {
                ...process.env,
                PEONYAI_HOST_URL: "http://127.0.0.1:0",
                PEONYAI_REPORT_HOST_READY: "1",
                PEONYAI_HOST_TOKEN: token,
                PEONYAI_DATA_DIR: directory,
                PEONYAI_DATABASE_PROVIDER: "Sqlite",
                PEONYAI_DATABASE_CONNECTION_STRING: "",
                AZURE_TOKEN_CREDENTIALS: "EnvironmentCredential",
                AZURE_TENANT_ID: "",
                AZURE_CLIENT_ID: "",
                DOTNET_ENVIRONMENT: "Production",
                ASPNETCORE_ENVIRONMENT: "Production",
            },
            stdio: ["ignore", "pipe", "pipe"],
        },
    );
    let application: Awaited<ReturnType<typeof _electron.launch>> | undefined;
    try {
        const baseUrl = await new Promise<string>((resolveAddress, reject) => {
            const timeout = setTimeout(
                () => reject(new Error("Test host did not start.")),
                20_000,
            );
            let output = "";
            host.stdout.on("data", (chunk: Buffer) => {
                output += chunk.toString();
                const address =
                    /^PEONYAI_HOST_READY (http:\/\/127\.0\.0\.1:[1-9]\d*)$/m.exec(
                        output,
                    )?.[1];
                if (address) {
                    clearTimeout(timeout);
                    resolveAddress(address);
                }
            });
            host.on("error", (error) => {
                clearTimeout(timeout);
                reject(error);
            });
            host.on("exit", () => {
                clearTimeout(timeout);
                reject(new Error("Test host exited."));
            });
            host.stderr.resume();
        });
        const environment = Object.fromEntries(
            Object.entries(process.env).filter(
                ([key, value]) =>
                    value !== undefined &&
                    key !== "ELECTRON_RUN_AS_NODE" &&
                    key !== "ELECTRON_RENDERER_URL",
            ),
        ) as Record<string, string>;
        application = await _electron.launch({
            args: [resolve(desktopDirectory, "out/main/index.js")],
            env: {
                ...environment,
                PEONYAI_HOST_URL: baseUrl,
                PEONYAI_HOST_TOKEN: token,
                PEONYAI_DESKTOP_DATA_DIR: directory,
            },
        });
        const page = await application.firstWindow();
        const agentPicker = page
            .locator(".pill-btn")
            .filter({ has: page.locator(".agent-dot") });
        await expect(agentPicker).toHaveText("Peony Agent");
        await agentPicker.click();
        await expect(
            page
                .locator(".popover-item-title")
                .filter({ hasText: /^Peony Agent$/ }),
        ).toHaveCount(1);
        await agentPicker.click();
        await page.getByRole("button", { name: "设置", exact: true }).click();
        await page.getByRole("button", { name: "智能体", exact: true }).click();
        const peonyCard = page.locator(".agent-card").filter({
            has: page.getByRole("heading", {
                name: "Peony Agent",
                exact: true,
            }),
        });
        await expect(peonyCard).toHaveCount(1);
        await expect(
            peonyCard.getByRole("button", { name: "删除", exact: true }),
        ).toHaveCount(0);
        await peonyCard
            .getByRole("button", { name: "编辑", exact: true })
            .click();
        const studio = page.locator(".studio-form");
        await expect(studio.locator("textarea")).toHaveValue(/工作原则/);
        await studio.locator("input").nth(0).fill("Edited Peony");
        await studio.locator("input").nth(1).fill("Edited description");
        await studio
            .locator("textarea")
            .fill("Edited instructions\nKeep the second line.");
        const agentUpdate = page.waitForResponse(
            (response) =>
                response.url() === `${baseUrl}/api/agents/custom/peony-agent` &&
                response.request().method() === "PUT",
        );
        await page.getByRole("button", { name: "保存", exact: true }).click();
        const updatedAgentResponse = await agentUpdate;
        expect(updatedAgentResponse.status()).toBe(200);
        expect(await updatedAgentResponse.json()).toMatchObject({
            id: "peony-agent",
            name: "Edited Peony",
            description: "Edited description",
            instructions: "Edited instructions\nKeep the second line.",
        });
        await expect(
            page.getByRole("heading", { name: "Edited Peony", exact: true }),
        ).toHaveCount(1);
        await page.reload();
        await expect(agentPicker).toHaveText("Edited Peony");
        await agentPicker.click();
        await expect(
            page
                .locator(".popover-item-title")
                .filter({ hasText: /^Edited Peony$/ }),
        ).toHaveCount(1);
        await agentPicker.click();
        await page.getByRole("button", { name: "设置", exact: true }).click();
        await page.getByRole("button", { name: "智能体", exact: true }).click();
        await page
            .locator(".agent-card")
            .filter({
                has: page.getByRole("heading", {
                    name: "Edited Peony",
                    exact: true,
                }),
            })
            .getByRole("button", { name: "编辑", exact: true })
            .click();
        await expect(studio.locator("textarea")).toHaveValue(
            "Edited instructions\nKeep the second line.",
        );
        await page.screenshot({
            path: test.info().outputPath("default-agent-editor.png"),
        });
        await page
            .getByRole("button", { name: "返回列表", exact: true })
            .click();
        await page
            .getByRole("button", { name: "模型与密钥", exact: true })
            .click();
        const cases = [
            ["OpenAIChatCompletions", "Custom", "None"],
            ["OpenAIResponses", "OpenAI", "ApiKey"],
            ["AnthropicMessages", "Anthropic", "ApiKey"],
            ["GeminiGenerateContent", "Google", "ApiKey"],
            ["AnthropicMessages", "Azure", "ApiKey"],
            ["OpenAIResponses", "Azure", "AzureCli"],
            ["OpenAIChatCompletions", "Azure", "ClientSecret"],
            ["OpenAIResponses", "Azure", "DefaultAzureCredential"],
        ];
        const providerIds = new Map<string, string>();
        for (const [apiFormat, endpointType, authenticationMethod] of cases) {
            const name = `${apiFormat}-${endpointType}-${authenticationMethod}`;
            const deployment =
                authenticationMethod === "AzureCli"
                    ? azureDeployment
                    : "test-deployment";
            const updatedDeployment =
                liveAzureCli && authenticationMethod === "AzureCli"
                    ? deployment
                    : "updated-deployment";
            await page
                .getByRole("button", { name: "+ 添加模型提供方", exact: true })
                .click();
            await page.locator("#provider-name").fill(name);
            await page.locator("#provider-service").selectOption(endpointType);
            await page.locator("#provider-type").selectOption(apiFormat);
            const authentication = page.locator("#provider-authentication");
            if (endpointType === "Azure") {
                await expect(authentication).toHaveValue("DefaultAzureCredential");
            } else {
                await expect(authentication.locator("option[value=DefaultAzureCredential]")).toHaveCount(0);
            }
            if (authenticationMethod !== "DefaultAzureCredential") {
                await authentication.selectOption(authenticationMethod);
            } else {
                await expect(authentication.locator("option:checked")).toHaveText("Azure 默认凭据");
                await expect(page.locator("#provider-secret, #provider-tenant, #provider-client, #provider-subscription")).toHaveCount(0);
            }
            await page.locator("#provider-model").fill(deployment);
            if (endpointType === "Custom") {
                await page
                    .locator("#provider-endpoint")
                    .fill("http://127.0.0.1:11434/v1");
            }
            if (endpointType === "Azure") {
                await page.locator("#provider-endpoint").fill(azureEndpoint);
                if (authenticationMethod === "AzureCli") {
                    await page.locator("#provider-tenant").fill(azureTenant);
                    await page
                        .locator("#provider-subscription")
                        .fill(azureSubscription);
                    await expect(page.locator("#provider-secret")).toHaveCount(
                        0,
                    );
                }
                if (authenticationMethod === "ClientSecret") {
                    await page
                        .locator("#provider-tenant")
                        .fill("11111111-1111-1111-1111-111111111111");
                    await page
                        .locator("#provider-client")
                        .fill("22222222-2222-2222-2222-222222222222");
                }
            }
            if (
                authenticationMethod === "ApiKey" ||
                authenticationMethod === "ClientSecret"
            ) {
                await page.locator("#provider-secret").fill(secret);
            }
            const creation = page.waitForResponse(
                (response) =>
                    response.url() === `${baseUrl}/api/models/providers` &&
                    response.request().method() === "POST",
            );
            await page
                .getByRole("button", { name: "保存", exact: true })
                .click();
            const createdResponse = await creation;
            expect(createdResponse.status()).toBe(200);
            const provider = await createdResponse.json();
            providerIds.set(name, provider.id);
            expect(provider).toMatchObject({
                name,
                apiFormat,
                endpointType,
                authenticationMethod,
            });
            expect(provider).not.toHaveProperty("type");
            expect(provider).not.toHaveProperty("kind");
            expect(provider).not.toHaveProperty("authenticationKind");
            if (authenticationMethod === "DefaultAzureCredential") {
                expect(provider).toMatchObject({ tenantId: null, clientId: null, subscriptionId: null });
            }
            await expect(page.locator("#provider-name")).toHaveCount(0);
            const row = page.locator(".pref-row").filter({
                has: page.getByRole("heading", {
                    name: `${name} · ${deployment}`,
                    exact: true,
                }),
            });
            await row
                .getByRole("button", { name: "编辑", exact: true })
                .click();
            await expect(page.locator("#provider-type")).toHaveValue(apiFormat);
            await expect(page.locator("#provider-service")).toHaveValue(
                endpointType,
            );
            await expect(page.locator("#provider-name")).toHaveValue(name);
            await expect(page.locator("#provider-model")).toHaveValue(
                deployment,
            );
            await expect(page.locator(".pref-row")).toHaveCount(0);
            if (endpointType === "Azure") {
                await expect(page.locator("#provider-endpoint")).toHaveValue(
                    azureEndpoint,
                );
                await expect(
                    page.locator("#provider-authentication"),
                ).toHaveValue(authenticationMethod);
                if (authenticationMethod === "AzureCli") {
                    await expect(page.locator("#provider-tenant")).toHaveValue(
                        azureTenant,
                    );
                    await expect(
                        page.locator("#provider-subscription"),
                    ).toHaveValue(azureSubscription);
                    expect(provider.subscriptionId).toBe(azureSubscription);
                }
                if (authenticationMethod === "ClientSecret") {
                    await expect(page.locator("#provider-tenant")).toHaveValue(
                        "11111111-1111-1111-1111-111111111111",
                    );
                    await expect(page.locator("#provider-client")).toHaveValue(
                        "22222222-2222-2222-2222-222222222222",
                    );
                }
            }
            await page.locator("#provider-model").fill(updatedDeployment);
            const updatedFormat =
                endpointType === "OpenAI" ? "OpenAIChatCompletions" : apiFormat;
            await page.locator("#provider-type").selectOption(updatedFormat);
            if (endpointType === "Azure" && apiFormat === "AnthropicMessages") {
                await page.screenshot({
                    path: test
                        .info()
                        .outputPath("azure-anthropic-model-editor.png"),
                });
            }
            const update = page.waitForResponse(
                (response) =>
                    response.url() ===
                        `${baseUrl}/api/models/providers/${provider.id}` &&
                    response.request().method() === "PUT",
            );
            await page
                .getByRole("button", { name: "保存", exact: true })
                .click();
            const updatedResponse = await update;
            expect(updatedResponse.status()).toBe(200);
            expect(await updatedResponse.json()).toMatchObject({
                apiFormat: updatedFormat,
                endpointType,
                authenticationMethod,
            });
            await expect(page.locator("#provider-name")).toHaveCount(0);
            if (liveAzureCli && authenticationMethod === "AzureCli") {
                const cliRow = page.locator(".pref-row").filter({
                    has: page.getByRole("heading", {
                        name: `${name} · ${updatedDeployment}`,
                        exact: true,
                    }),
                });
                const connection = page.waitForResponse(
                    (response) =>
                        response.url() ===
                        `${baseUrl}/api/models/providers/${provider.id}/test`,
                );
                await cliRow
                    .getByRole("button", { name: "测试连接", exact: true })
                    .click();
                expect(await (await connection).json()).toMatchObject({
                    success: true,
                });
                await cliRow
                    .getByRole("button", { name: "编辑", exact: true })
                    .click();
                await page
                    .locator("#provider-tenant")
                    .fill("11111111-1111-1111-1111-111111111111");
                const mismatchedUpdate = page.waitForResponse(
                    (response) =>
                        response.url() ===
                            `${baseUrl}/api/models/providers/${provider.id}` &&
                        response.request().method() === "PUT",
                );
                await page
                    .getByRole("button", { name: "保存", exact: true })
                    .click();
                expect((await mismatchedUpdate).status()).toBe(200);
                const rejectedConnection = page.waitForResponse(
                    (response) =>
                        response.url() ===
                        `${baseUrl}/api/models/providers/${provider.id}/test`,
                );
                await cliRow
                    .getByRole("button", { name: "测试连接", exact: true })
                    .click();
                const rejected = await (await rejectedConnection).json();
                expect(rejected.success).toBe(false);
                expect(rejected.message).not.toContain(secret);
            }
            if (
                authenticationMethod === "ApiKey" ||
                authenticationMethod === "ClientSecret"
            ) {
                const preserved = await page.evaluate(async (id) => {
                    const secrets = await window.peonyai!.loadAllSecrets();
                    return (
                        secrets[`model:${id}`] ===
                        "peonyai-e2e-not-a-real-credential"
                    );
                }, provider.id);
                expect(preserved).toBe(true);
            }
        }
        await page.reload();
        await page.getByRole("button", { name: "设置", exact: true }).click();
        await page
            .getByRole("button", { name: "模型与密钥", exact: true })
            .click();
        for (const [apiFormat, endpointType, authenticationMethod] of cases) {
            const deployment =
                liveAzureCli && authenticationMethod === "AzureCli"
                    ? azureDeployment
                    : "updated-deployment";
            await expect(
                page.getByRole("heading", {
                    name: `${apiFormat}-${endpointType}-${authenticationMethod} · ${deployment}`,
                    exact: true,
                }),
            ).toBeVisible();
        }
        const encrypted = await readFile(
            join(directory, "secrets.enc.json"),
            "utf8",
        );
        expect(Object.keys(JSON.parse(encrypted))).toHaveLength(5);
        expect(encrypted).not.toContain(secret);

        const automaticName = "OpenAIResponses-Azure-DefaultAzureCredential";
        const automaticId = providerIds.get(automaticName)!;
        expect(JSON.parse(encrypted)).not.toHaveProperty(`model:${automaticId}`);
        const automaticRow = page.locator(".pref-row").filter({
            has: page.getByRole("heading", { name: `${automaticName} · updated-deployment`, exact: true }),
        });
        const testUrl = `${baseUrl}/api/models/providers/${automaticId}/test`;
        const testConnection = automaticRow.getByRole("button", { name: "测试连接", exact: true });
        const testButtonBounds = await testConnection.boundingBox();
        const pending = Promise.withResolvers<void>();
        await page.emulateMedia({ reducedMotion: "no-preference" });
        await page.route(testUrl, async (route) => {
            await pending.promise;
            await route.continue();
        });
        try {
            await testConnection.click();
            await expect(testConnection).toBeDisabled();
            await expect(testConnection).toHaveAttribute("aria-busy", "true");
            await expect(page.locator("button[aria-busy=true]")).toHaveCount(1);
            await expect(testConnection.locator("svg")).toHaveCSS("animation-name", "spin");
            expect(await testConnection.boundingBox()).toEqual(testButtonBounds);
            await page.emulateMedia({ reducedMotion: "reduce" });
            await expect(testConnection.locator("svg")).toHaveCSS("animation-name", "none");
        } finally {
            pending.resolve();
        }
        expect(await (await page.waitForResponse(testUrl)).json()).toMatchObject({
            success: false,
            errorCode: "model.connection_default_azure_credential_unavailable",
        });
        await page.unroute(testUrl);
        await expect(testConnection).toBeEnabled();
        await expect(testConnection).toHaveAttribute("aria-busy", "false");
        await expect(page.getByText(/未找到可用的 Azure 默认凭据/)).toBeVisible();
        await automaticRow.getByRole("button", { name: "编辑", exact: true }).click();
        await application.evaluate(({ BrowserWindow }) => {
            const window = BrowserWindow.getAllWindows()[0];
            const [width, height] = window.getMinimumSize();
            window.setSize(width, height);
        });
        await page.getByRole("button", { name: "切换深浅模式" }).click();
        await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
        await page.getByRole("button", { name: "切换为英语" }).click();
        const automaticAuthentication = page.locator("#provider-authentication");
        await expect(automaticAuthentication.locator("option:checked")).toHaveText("Azure default credential");
        await page.screenshot({ path: test.info().outputPath("azure-default-credential-editor.png") });
        await automaticAuthentication.selectOption("AzureCli");
        await expect(page.locator("#provider-tenant")).toBeVisible();
        await expect(page.locator("#provider-subscription")).toBeVisible();
        await automaticAuthentication.selectOption("DefaultAzureCredential");
        await expect(page.locator("#provider-secret, #provider-tenant, #provider-client, #provider-subscription")).toHaveCount(0);
        await page.getByRole("button", { name: "Switch to Simplified Chinese" }).click();
        await page.reload();
        await page.getByRole("button", { name: "设置", exact: true }).click();
        await page.getByRole("button", { name: "模型与密钥", exact: true }).click();
        await expect(automaticRow).toBeVisible();

        for (const [name, missing] of [
            ["OpenAIResponses-OpenAI-ApiKey", true],
            ["AnthropicMessages-Anthropic-ApiKey", false],
        ] as const) {
            const id = providerIds.get(name)!;
            const url = `${baseUrl}/api/models/providers/${encodeURIComponent(id)}`;
            if (missing) {
                const removedOutsideRenderer = await fetch(url, {
                    method: "DELETE",
                    headers: { "X-PeonyAI-Token": token },
                });
                expect(removedOutsideRenderer.status).toBe(204);
            }

            const row = page.locator(".pref-row").filter({
                has: page.getByRole("heading", {
                    name: `${name} · updated-deployment`,
                    exact: true,
                }),
            });
            const deletion = page.waitForResponse(
                (response) => response.url() === url && response.request().method() === "DELETE",
            );
            await row.getByRole("button", { name: "删除", exact: true }).click();
            expect((await deletion).status()).toBe(missing ? 404 : 204);
            await expect(row).toHaveCount(missing ? 1 : 0);
            const hasSecret = await page.evaluate(async (providerId) => {
                const stored = await window.peonyai!.loadAllSecrets();
                return Object.hasOwn(stored, `model:${providerId}`);
            }, id);
            expect(hasSecret).toBe(missing);
        }
    } finally {
        await application?.close();
        if (host.exitCode === null) {
            const exited = once(host, "exit");
            host.kill();
            await exited;
        }
        await rm(directory, { recursive: true, force: true });
    }
});
