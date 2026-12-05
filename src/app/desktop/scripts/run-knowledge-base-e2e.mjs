import { spawn } from "node:child_process";
import { randomBytes } from "node:crypto";
import { createServer as createHttpServer } from "node:http";
import { createServer as createTcpServer } from "node:net";
import { existsSync } from "node:fs";
import { mkdtemp, readFile, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const scriptDirectory = dirname(fileURLToPath(import.meta.url));
const desktopDirectory = resolve(scriptDirectory, "..");
const repositoryRoot = resolve(desktopDirectory, "../../..");
const containerImages = JSON.parse(
    await readFile(
        join(repositoryRoot, "images/container-images.json"),
        "utf8",
    ),
);
const runId = `${Date.now()}-${process.pid}`;
const postgresContainer = `peonyai-kb-e2e-postgres-${runId}`;
const redisContainer = `peonyai-kb-e2e-redis-${runId}`;
const postgresDatabase = "PeonyAI";
const postgresPassword = randomBytes(24).toString("hex");
const adminPassword = `${randomBytes(24).toString("hex")}Aa1!`;
const testTempDirectory = await mkdtemp(join(tmpdir(), "peonyai-kb-e2e-"));
const dotnet =
    process.env.PEONYAI_E2E_DOTNET ??
    (existsSync("/usr/local/share/dotnet/dotnet")
        ? "/usr/local/share/dotnet/dotnet"
        : "dotnet");
const managedProcesses = [];
const managedContainers = [];
let liteLLMServer = null;

try {
    await run(dotnet, ["build", "PeonyAI.slnx"], {
        cwd: repositoryRoot,
        stdio: "inherit",
    });
    await run("docker", ["info", "--format", "{{.ServerVersion}}"], {
        cwd: repositoryRoot,
    });

    await startContainer(postgresContainer, [
        "-e",
        `POSTGRES_PASSWORD=${postgresPassword}`,
        "-e",
        `POSTGRES_DB=${postgresDatabase}`,
        "-p",
        "127.0.0.1::5432",
        containerImages.Tests.Postgres,
    ]);
    await startContainer(redisContainer, [
        "-p",
        "127.0.0.1::6379",
        containerImages.Tests.Redis,
    ]);
    await waitForCommand(
        "PostgreSQL",
        "docker",
        ["exec", postgresContainer, "pg_isready", "-U", "postgres", "-d", postgresDatabase],
        60_000,
    );
    await waitForCommand(
        "Redis",
        "docker",
        ["exec", redisContainer, "redis-cli", "ping"],
        30_000,
    );

    const postgresPort = await getContainerPort(postgresContainer, "5432/tcp");
    const redisPort = await getContainerPort(redisContainer, "6379/tcp");
    const webApiPort = await getAvailablePort();
    const liteLLMPort = await getAvailablePort();
    liteLLMServer = await startLiteLLMStub(liteLLMPort);
    const connectionString =
        `Host=127.0.0.1;Port=${postgresPort};Database=${postgresDatabase};` +
        `Username=postgres;Password=${postgresPassword};Include Error Detail=true`;
    const applicationEnvironment = {
        ...process.env,
        TMPDIR: testTempDirectory,
        DOTNET_ENVIRONMENT: "Development",
        ASPNETCORE_ENVIRONMENT: "Development",
        ConnectionStrings__PeonyAI: connectionString,
        ConnectionStrings__redis: `127.0.0.1:${redisPort}`,
        PeonyAI__LiteLLM__Endpoint: `http://127.0.0.1:${liteLLMPort}/`,
        PeonyAI__LiteLLM__ApiKey: "e2e-unused",
        PeonyAI__Persistence__Seed__AdminPassword: adminPassword,
        PeonyAI__Persistence__Seed__SampleDataEnabled: "false",
        Logging__LogLevel__Microsoft: "Warning",
        "Logging__LogLevel__Microsoft.EntityFrameworkCore": "Warning",
        "Logging__LogLevel__Microsoft.Hosting.Lifetime": "Information",
        OTEL_SDK_DISABLED: "true",
    };

    await run(
        dotnet,
        [
            join(
                repositoryRoot,
                "src/core/PeonyAI.Migrator/bin/Debug/net10.0/PeonyAI.Migrator.dll",
            ),
        ],
        {
            cwd: repositoryRoot,
            env: {
                ...applicationEnvironment,
                PeonyAI__Persistence__Provider: "Postgres",
            },
            stdio: "inherit",
        },
    );

    const webApi = startManagedProcess(
        "WebApi",
        dotnet,
        [
            join(
                repositoryRoot,
                "src/core/PeonyAI.WebApi/bin/Debug/net10.0/PeonyAI.WebApi.dll",
            ),
        ],
        {
            ...applicationEnvironment,
            ASPNETCORE_URLS: `http://127.0.0.1:${webApiPort}`,
        },
    );
    const worker = startManagedProcess(
        "Worker",
        dotnet,
        [
            join(
                repositoryRoot,
                "src/core/PeonyAI.Worker/bin/Debug/net10.0/PeonyAI.Worker.dll",
            ),
        ],
        applicationEnvironment,
    );
    await Promise.all([
        waitForHttp(`http://127.0.0.1:${webApiPort}/healthz`, webApi, 60_000),
        waitForOutput(worker, "Application started", 60_000),
    ]);

    await run(
        process.platform === "win32" ? "npx.cmd" : "npx",
        ["playwright", "test", "tests/knowledge-base-e2e.spec.ts", "--workers=1"],
        {
            cwd: desktopDirectory,
            env: {
                ...process.env,
                TMPDIR: testTempDirectory,
                PEONYAI_E2E_WEBAPI_URL: `http://127.0.0.1:${webApiPort}`,
                PEONYAI_E2E_USERNAME: "admin",
                PEONYAI_E2E_PASSWORD: adminPassword,
            },
            stdio: "inherit",
        },
    );
} catch (error) {
    for (const processState of managedProcesses) {
        process.stderr.write(
            `\n[${processState.name}] recent output before E2E failure:\n${processState.output}\n`,
        );
    }
    throw error;
} finally {
    await Promise.allSettled(managedProcesses.map(stopManagedProcess));
    if (liteLLMServer) {
        await new Promise((resolveClose, reject) =>
            liteLLMServer.close((error) =>
                error ? reject(error) : resolveClose(),
            ),
        );
    }
    await Promise.allSettled(
        managedContainers.map((container) =>
            run("docker", ["stop", "--time", "2", container], {
                cwd: repositoryRoot,
            }),
        ),
    );
    await rm(testTempDirectory, { recursive: true, force: true });
}

async function startContainer(name, arguments_) {
    await run(
        "docker",
        ["run", "--detach", "--rm", "--name", name, ...arguments_],
        { cwd: repositoryRoot },
    );
    managedContainers.push(name);
}

async function getContainerPort(container, port) {
    const result = await run("docker", ["port", container, port], {
        cwd: repositoryRoot,
    });
    const match = result.stdout.trim().match(/:(\d+)$/);
    if (!match) {
        throw new Error(`Docker did not publish ${container} port ${port}.`);
    }
    return Number.parseInt(match[1], 10);
}

async function getAvailablePort() {
    return await new Promise((resolvePort, reject) => {
        const server = createTcpServer();
        server.once("error", reject);
        server.listen(0, "127.0.0.1", () => {
            const address = server.address();
            if (!address || typeof address === "string") {
                server.close();
                reject(new Error("Unable to allocate an E2E WebApi port."));
                return;
            }
            server.close((error) =>
                error ? reject(error) : resolvePort(address.port),
            );
        });
    });
}

async function startLiteLLMStub(port) {
    const server = createHttpServer((request, response) => {
        if (
            request.method === "GET" &&
            (request.url === "/v1/models" ||
                request.url === "/model_group/info")
        ) {
            response.setHeader("Content-Type", "application/json");
            response.end(JSON.stringify({ data: [] }));
            return;
        }

        response.statusCode = 404;
        response.end();
    });
    await new Promise((resolveListen, reject) => {
        server.once("error", reject);
        server.listen(port, "127.0.0.1", resolveListen);
    });
    return server;
}

function startManagedProcess(name, command, arguments_, environment) {
    const child = spawn(command, arguments_, {
        cwd: repositoryRoot,
        env: environment,
        stdio: ["ignore", "pipe", "pipe"],
    });
    const processState = { name, child, output: "" };
    const capture = (chunk) => {
        const text = chunk.toString();
        processState.output = `${processState.output}${text}`.slice(-40_000);
        process.stdout.write(`[${name}] ${text}`);
    };
    child.stdout.on("data", capture);
    child.stderr.on("data", capture);
    managedProcesses.push(processState);
    return processState;
}

async function stopManagedProcess(processState) {
    if (processState.child.exitCode !== null) return;
    processState.child.kill("SIGTERM");
    const exited = await Promise.race([
        new Promise((resolveExit) =>
            processState.child.once("exit", () => resolveExit(true)),
        ),
        delay(5_000).then(() => false),
    ]);
    if (!exited) processState.child.kill("SIGKILL");
}

async function waitForOutput(processState, text, timeoutMilliseconds) {
    const deadline = Date.now() + timeoutMilliseconds;
    while (Date.now() < deadline) {
        assertProcessRunning(processState);
        if (processState.output.includes(text)) return;
        await delay(250);
    }
    throw new Error(
        `${processState.name} did not emit '${text}' within ${timeoutMilliseconds}ms.\n${processState.output}`,
    );
}

async function waitForHttp(url, processState, timeoutMilliseconds) {
    const deadline = Date.now() + timeoutMilliseconds;
    while (Date.now() < deadline) {
        assertProcessRunning(processState);
        try {
            const response = await fetch(url);
            if (response.ok) return;
        } catch {
            // The WebApi has not started listening yet.
        }
        await delay(250);
    }
    throw new Error(
        `${processState.name} did not become healthy within ${timeoutMilliseconds}ms.\n${processState.output}`,
    );
}

async function waitForCommand(name, command, arguments_, timeoutMilliseconds) {
    const deadline = Date.now() + timeoutMilliseconds;
    let lastOutput = "";
    while (Date.now() < deadline) {
        const result = await run(command, arguments_, {
            cwd: repositoryRoot,
            rejectOnFailure: false,
        });
        lastOutput = `${result.stdout}${result.stderr}`;
        if (result.exitCode === 0) return;
        await delay(250);
    }
    throw new Error(
        `${name} did not become ready within ${timeoutMilliseconds}ms.\n${lastOutput}`,
    );
}

function assertProcessRunning(processState) {
    if (processState.child.exitCode !== null) {
        throw new Error(
            `${processState.name} exited with code ${processState.child.exitCode}.\n${processState.output}`,
        );
    }
}

function run(command, arguments_, options = {}) {
    const {
        cwd,
        env = process.env,
        stdio = "pipe",
        rejectOnFailure = true,
    } = options;
    return new Promise((resolveRun, reject) => {
        const child = spawn(command, arguments_, { cwd, env, stdio });
        let stdout = "";
        let stderr = "";
        if (child.stdout) child.stdout.on("data", (chunk) => (stdout += chunk));
        if (child.stderr) child.stderr.on("data", (chunk) => (stderr += chunk));
        child.once("error", reject);
        child.once("exit", (exitCode) => {
            const result = { exitCode: exitCode ?? 1, stdout, stderr };
            if (result.exitCode !== 0 && rejectOnFailure) {
                reject(
                    new Error(
                        `${command} ${arguments_.join(" ")} exited with code ${result.exitCode}.\n${stdout}${stderr}`,
                    ),
                );
                return;
            }
            resolveRun(result);
        });
    });
}

function delay(milliseconds) {
    return new Promise((resolveDelay) => setTimeout(resolveDelay, milliseconds));
}