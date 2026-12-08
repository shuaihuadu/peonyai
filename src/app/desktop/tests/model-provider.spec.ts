import { test, expect, _electron } from "@playwright/test";
import { spawn } from "node:child_process";
import { randomBytes } from "node:crypto";
import { mkdtemp, readFile, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { resolve, join } from "node:path";
import { once } from "node:events";
import { fileURLToPath } from "node:url";

test("model providers save, edit and reload through real Electron IPC", async () => {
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
        await page.getByRole("button", { name: "设置", exact: true }).click();
        await page
            .getByRole("button", { name: "模型与密钥", exact: true })
            .click();
        const cases = [
            ["OpenAIChatCompletion", "ApiKey"],
            ["ClaudeMessages", "ApiKey"],
            ["OpenAICompatible", "ApiKey"],
            ["AzureOpenAI", "ApiKey"],
            ["AzureOpenAI", "AzureCli"],
            ["AzureOpenAI", "ClientSecret"],
        ];
        for (const [type, authenticationMethod] of cases) {
            const name = `${type}-${authenticationMethod}`;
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
            await page.locator("#provider-type").selectOption(type);
            await page.locator("#provider-model").fill(deployment);
            if (type === "AzureOpenAI") {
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
            if (authenticationMethod !== "AzureCli") {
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
                type,
                authenticationMethod,
            });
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
            await expect(page.locator("#provider-type")).toHaveValue(type);
            await expect(page.locator("#provider-name")).toHaveValue(name);
            await expect(page.locator("#provider-model")).toHaveValue(
                deployment,
            );
            await expect(page.locator(".pref-row")).toHaveCount(0);
            if (type === "AzureOpenAI") {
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
            const update = page.waitForResponse(
                (response) =>
                    response.url() ===
                        `${baseUrl}/api/models/providers/${provider.id}` &&
                    response.request().method() === "PUT",
            );
            await page
                .getByRole("button", { name: "保存", exact: true })
                .click();
            expect((await update).status()).toBe(200);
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
                expect(rejected.message).toContain("tenant");
            }
            if (authenticationMethod !== "AzureCli") {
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
        for (const [type, authenticationMethod] of cases) {
            const deployment =
                liveAzureCli && authenticationMethod === "AzureCli"
                    ? azureDeployment
                    : "updated-deployment";
            await expect(
                page.getByRole("heading", {
                    name: `${type}-${authenticationMethod} · ${deployment}`,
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
