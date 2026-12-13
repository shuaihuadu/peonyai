import { test, expect, _electron } from "@playwright/test";
import { execFileSync, spawn } from "node:child_process";
import { randomBytes } from "node:crypto";
import { existsSync } from "node:fs";
import { mkdtemp, readFile, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { resolve, join } from "node:path";
import { once } from "node:events";
import { fileURLToPath, pathToFileURL } from "node:url";

for (const migrationFails of [false, true]) {
    test(`embedded host ${migrationFails ? "blocks API startup when migration fails" : "migrates before first API startup"}`, async () => {
        test.setTimeout(90_000);
        const directory = await mkdtemp(join(tmpdir(), "peonyai-startup-e2e-"));
        const desktopDirectory = fileURLToPath(new URL("../", import.meta.url));
        const apiStarted = join(directory, "api-started");
        const migrationFailed = join(directory, "migration-failed");
        const bootstrap = join(directory, "bootstrap.mjs");
        await writeFile(
            bootstrap,
            `import { app } from "electron";
import childProcess from "node:child_process";
import { writeFileSync } from "node:fs";
import { syncBuiltinESMExports } from "node:module";
const originalSpawn = childProcess.spawn;
childProcess.spawn = (...args) => {
    if (String(args[0]).includes("PeonyAI.Api")) {
        writeFileSync(${JSON.stringify(apiStarted)}, "started");
    }
    return originalSpawn(...args);
};
syncBuiltinESMExports();
app.setPath("userData", ${JSON.stringify(directory)});
Object.defineProperty(app, "isPackaged", { value: true });
Object.defineProperty(process, "resourcesPath", { value: ${JSON.stringify(join(desktopDirectory, "resources"))} });
process.on("unhandledRejection", () => {
    writeFileSync(${JSON.stringify(migrationFailed)}, "failed");
    app.quit();
});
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
        try {
            try {
                application = await _electron.launch({
                    args: [bootstrap],
                    env: {
                        ...environment,
                        PEONYAI_DATABASE_PROVIDER: migrationFails
                            ? "Unsupported"
                            : "Sqlite",
                        PEONYAI_DATABASE_CONNECTION_STRING: "",
                    },
                });
            } catch (error) {
                if (!migrationFails) throw error;
            }
            if (migrationFails) {
                await expect.poll(() => existsSync(migrationFailed)).toBe(true);
                expect(existsSync(apiStarted)).toBe(false);
                expect(existsSync(join(directory, "peonyai.db"))).toBe(false);
            } else {
                expect(application).toBeDefined();
                expect(
                    await application!.evaluate(({ app }) =>
                        app.getPath("userData"),
                    ),
                ).toBe(directory);
                const page = await application!.firstWindow();
                await expect(
                    page
                        .locator(".pill-btn")
                        .filter({ has: page.locator(".agent-dot") }),
                ).toHaveText("Peony Agent", { timeout: 30_000 });
                expect(existsSync(apiStarted)).toBe(true);
                expect(existsSync(join(directory, "peonyai.db"))).toBe(true);
                expect(existsSync(migrationFailed)).toBe(false);
                await page
                    .getByRole("button", { name: "设置", exact: true })
                    .click();
                await page
                    .getByRole("button", { name: "智能体", exact: true })
                    .click();
                const peony = page.locator(".agent-card").filter({
                    has: page.getByRole("heading", {
                        name: "Peony Agent",
                        exact: true,
                    }),
                });
                await peony
                    .getByRole("button", { name: "编辑", exact: true })
                    .click();
                await expect(page.locator(".studio-form textarea")).toHaveValue(
                    /工作原则/,
                );
            }
        } finally {
            await application?.close().catch(() => undefined);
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
                PEONYAI_HOST_TOKEN: token,
                PEONYAI_DATA_DIR: directory,
                DOTNET_ENVIRONMENT: "Production",
                ASPNETCORE_ENVIRONMENT: "Production",
                "Logging__LogLevel__Microsoft.Hosting.Lifetime": "Information",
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
                    /Now listening on: (http:\/\/127\.0\.0\.1:\d+)/.exec(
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
        ];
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
            await page
                .locator("#provider-authentication")
                .selectOption(authenticationMethod);
            await page.locator("#provider-model").fill(deployment);
            if (endpointType === "Custom") {
                await page
                    .locator("#provider-endpoint")
                    .fill("http://127.0.0.1:11434/v1");
            }
            if (endpointType === "Azure") {
                await page.locator("#provider-endpoint").fill(azureEndpoint);
                await page
                    .locator("#provider-authentication")
                    .selectOption(authenticationMethod);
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
            expect(provider).toMatchObject({
                name,
                apiFormat,
                endpointType,
                authenticationMethod,
            });
            expect(provider).not.toHaveProperty("type");
            expect(provider).not.toHaveProperty("kind");
            expect(provider).not.toHaveProperty("authenticationKind");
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
