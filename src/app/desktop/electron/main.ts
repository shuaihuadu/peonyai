import {
    app,
    BrowserWindow,
    dialog,
    ipcMain,
    net,
    protocol,
    safeStorage,
    screen,
    shell,
} from "electron";
import { execFile, spawn, type ChildProcess } from "node:child_process";
import { randomBytes } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { extname, isAbsolute, join } from "node:path";
import { createInterface } from "node:readline";
import { pathToFileURL } from "node:url";
import type { HostConnection, HostLifecycle } from "../src/global.js";

declare const __PEONYAI_BUILD_NUMBER__: string;
declare const __PEONYAI_COMMIT_SHA__: string;

app.setName("Peony AI");

const desktopScheme = "peonyai";
const desktopHost = "desktop";
const rendererDirectory = join(__dirname, "../renderer");

if (app.isPackaged) {
    protocol.registerSchemesAsPrivileged([{
        scheme: desktopScheme,
        privileges: { standard: true, secure: true, supportFetchAPI: true, corsEnabled: true },
    }]);
}

if (!app.isPackaged && process.env.PEONYAI_DESKTOP_DATA_DIR) {
    mkdirSync(process.env.PEONYAI_DESKTOP_DATA_DIR, { recursive: true });
    app.setPath("userData", process.env.PEONYAI_DESKTOP_DATA_DIR);
}

let hostConnection: HostConnection | null = app.isPackaged ? null : {
    baseUrl: process.env.PEONYAI_HOST_URL || "http://127.0.0.1:19900",
    token: process.env.PEONYAI_HOST_TOKEN || null,
};
let hostLifecycle: HostLifecycle = { state: app.isPackaged ? "starting" : "external" };

const applicationIconPath = join(
    __dirname,
    app.isPackaged ? "../renderer" : "../../public",
    process.platform === "darwin" ? "logo-mac.png" : "logo.png",
);
let localSidecarProcess: ChildProcess | null = null;
let migratorProcess: ChildProcess | null = null;
let startingSidecar: Promise<void> | null = null;
let quitting = false;

const getSecretsFilePath = (): string => {
    const dir = app.getPath("userData");
    mkdirSync(dir, { recursive: true });
    return join(dir, "secrets.enc.json");
};

const readEncryptedSecrets = (): Record<string, string> => {
    const filePath = getSecretsFilePath();
    if (!existsSync(filePath)) return {};
    try {
        const raw = readFileSync(filePath, "utf8");
        const parsed = JSON.parse(raw) as Record<string, string>;
        return parsed && typeof parsed === "object" ? parsed : {};
    } catch {
        return {};
    }
};

const writeEncryptedSecrets = (records: Record<string, string>): void => {
    const filePath = getSecretsFilePath();
    writeFileSync(filePath, JSON.stringify(records, null, 2), "utf8");
};

async function waitForHostAddress(child: ChildProcess): Promise<string> {
    if (!child.stdout) throw new Error("Missing local host output.");
    const output = createInterface({ input: child.stdout });
    let timer: ReturnType<typeof setTimeout> | undefined;
    try {
        return await new Promise<string>((resolve, reject) => {
            timer = setTimeout(() => reject(new Error("Local host startup timed out.")), 20_000);
            child.once("error", reject);
            child.once("exit", () => reject(new Error("Local host exited before startup.")));
            output.on("line", (line) => {
                const match = /^PEONYAI_HOST_READY (http:\/\/127\.0\.0\.1:([1-9]\d{0,4}))$/.exec(line);
                if (match && Number(match[2]) <= 65535) resolve(match[1]);
            });
        });
    } finally {
        clearTimeout(timer);
        output.close();
        child.stdout.resume();
    }
}

async function terminateSidecar(): Promise<boolean> {
    const child = localSidecarProcess;
    if (!child) return true;
    return new Promise((resolve) => {
        const force = setTimeout(() => child.kill("SIGKILL"), 2_000);
        const deadline = setTimeout(() => resolve(false), 5_000);
        child.once("close", () => {
            clearTimeout(force);
            clearTimeout(deadline);
            resolve(true);
        });
        child.kill("SIGTERM");
    });
}

async function launchLocalSidecar(): Promise<void> {
    hostConnection = null;
    hostLifecycle = { state: "starting" };

    if (!(await terminateSidecar())) {
        hostLifecycle = { state: "failed", issue: "hostStartup" };
        return;
    }
    if (quitting) return;

    const executableName =
        process.platform === "win32" ? "PeonyAI.Api.exe" : "PeonyAI.Api";
    const executablePath = join(
        process.resourcesPath,
        "local-host",
        executableName,
    );

    const migratorPath = join(
        process.resourcesPath,
        "local-host",
        "migrator",
        process.platform === "win32"
            ? "PeonyAI.Migrator.exe"
            : "PeonyAI.Migrator",
    );
    if (!existsSync(executablePath) || !existsSync(migratorPath)) {
        hostLifecycle = { state: "failed", issue: "missingFiles" };
        return;
    }
    const token = randomBytes(24).toString("hex");
    const environment = {
        ...process.env,
        PEONYAI_HOST_URL: "http://127.0.0.1:0",
        PEONYAI_HOST_TOKEN: token,
        PEONYAI_DATA_DIR: app.getPath("userData"),
    };
    const migrated = await new Promise<boolean>((resolve) => {
        migratorProcess = execFile(
            migratorPath,
            [],
            { env: environment, timeout: 120_000, killSignal: "SIGKILL" },
            (error) => {
                migratorProcess = null;
                resolve(!error);
            },
        );
    });
    if (quitting) return;
    if (!migrated) {
        hostLifecycle = { state: "failed", issue: "migration" };
        return;
    }

    const child = spawn(executablePath, [], {
        env: { ...environment, PEONYAI_REPORT_HOST_READY: "1", PEONYAI_PACKAGED_DESKTOP: "1" },
        stdio: ["ignore", "pipe", "ignore"],
    });
    localSidecarProcess = child;
    child.once("close", () => {
        if (localSidecarProcess !== child) return;
        localSidecarProcess = null;
        hostConnection = null;
        if (!quitting && hostLifecycle.state === "ready") {
            hostLifecycle = { state: "offline", issue: "hostExited" };
        }
    });

    const baseUrl = await waitForHostAddress(child);
    if (quitting) return;
    if (localSidecarProcess !== child || child.exitCode !== null || child.signalCode !== null) {
        throw new Error("Local host exited during startup.");
    }
    hostConnection = { baseUrl, token };
    hostLifecycle = { state: "ready" };
}

const startLocalSidecar = (): void => {
    if (!app.isPackaged || quitting || startingSidecar) return;
    startingSidecar = launchLocalSidecar().catch(async () => {
        await terminateSidecar();
        if (!quitting) hostLifecycle = { state: "failed", issue: "hostStartup" };
    }).finally(() => {
        startingSidecar = null;
    });
};

const stopLocalSidecar = (): void => {
    quitting = true;
    migratorProcess?.kill("SIGKILL");
    localSidecarProcess?.kill("SIGTERM");
};

const registerIpcHandlers = (): void => {
    ipcMain.handle("peonyai:app-metadata", () => ({
        version: app.getVersion(),
        buildNumber: __PEONYAI_BUILD_NUMBER__ || null,
        commit: __PEONYAI_COMMIT_SHA__ || null,
    }));

    ipcMain.handle("peonyai:host-connection", () => hostConnection);
    ipcMain.handle("peonyai:host-lifecycle", () => hostLifecycle);
    ipcMain.handle("peonyai:host-retry", () => startLocalSidecar());

    ipcMain.handle(
        "peonyai:select-directory",
        async (_event, defaultPath?: string): Promise<string | null> => {
            const result = await dialog.showOpenDialog({
                defaultPath: defaultPath || undefined,
                properties: [
                    "openDirectory",
                    "createDirectory",
                    "showHiddenFiles",
                ],
            });
            if (result.canceled || result.filePaths.length === 0) {
                return null;
            }
            return result.filePaths[0];
        },
    );

    ipcMain.handle(
        "peonyai:select-path",
        async (
            _event,
            options?: {
                mode?: "file" | "directory" | "any";
                defaultPath?: string;
                title?: string;
            },
        ): Promise<string | null> => {
            const mode = options?.mode ?? "file";
            const properties: Array<
                | "openFile"
                | "openDirectory"
                | "createDirectory"
                | "showHiddenFiles"
            > =
                mode === "directory"
                    ? ["openDirectory", "createDirectory", "showHiddenFiles"]
                    : mode === "any" && process.platform === "darwin"
                      ? ["openFile", "openDirectory", "showHiddenFiles"]
                      : ["openFile", "showHiddenFiles"];
            const result = await dialog.showOpenDialog({
                title: options?.title,
                defaultPath: options?.defaultPath || undefined,
                properties,
            });
            if (result.canceled || result.filePaths.length === 0) {
                return null;
            }
            return result.filePaths[0];
        },
    );

    ipcMain.handle(
        "peonyai:open-task-artifact",
        async (_event, taskId: string, artifactId: string): Promise<boolean> => {
            if (typeof taskId !== "string" || typeof artifactId !== "string" || !taskId || !artifactId) return false;
            try {
                if (!hostConnection) return false;
                const response = await fetch(`${hostConnection.baseUrl}/api/tasks/${encodeURIComponent(taskId)}/artifacts/${encodeURIComponent(artifactId)}?preview=false`, {
                    headers: { "X-PeonyAI-Token": hostConnection.token || "" },
                    redirect: "error",
                    signal: AbortSignal.timeout(5_000),
                });
                if (!response.ok) return false;
                const { path } = await response.json() as { path?: unknown };
                if (typeof path !== "string" || !isAbsolute(path) ||
                    !/^\.(md|markdown|txt|csv|tsv|pdf|docx?|xlsx?|pptx?|odt|ods|odp|rtf|json|png|jpe?g|gif|webp|bmp|tiff?|mp3|mp4|wav|mov|zip)$/i.test(extname(path))) {
                    return false;
                }
                return (await shell.openPath(path)) === "";
            } catch {
                return false;
            }
        },
    );

    ipcMain.handle(
        "peonyai:open-external",
        async (_event, url: string): Promise<void> => {
            if (url.startsWith("https://") || url.startsWith("http://")) {
                await shell.openExternal(url);
            }
        },
    );

    ipcMain.handle(
        "peonyai:secret-available",
        (): boolean =>
            safeStorage.isEncryptionAvailable() &&
            (process.platform !== "linux" ||
                safeStorage.getSelectedStorageBackend() !== "basic_text"),
    );

    ipcMain.handle(
        "peonyai:secret-save",
        (_event, key: string, value: string): boolean => {
            if (!key) return false;
            const records = readEncryptedSecrets();
            if (!value) {
                delete records[key];
            } else if (
                safeStorage.isEncryptionAvailable() &&
                (process.platform !== "linux" ||
                    safeStorage.getSelectedStorageBackend() !== "basic_text")
            ) {
                records[key] = safeStorage
                    .encryptString(value)
                    .toString("base64");
            } else {
                throw new Error(
                    "Operating system secure storage is unavailable.",
                );
            }
            writeEncryptedSecrets(records);
            return true;
        },
    );

    ipcMain.handle("peonyai:secret-load-all", (): Record<string, string> => {
        const entries = Object.entries(readEncryptedSecrets());
        if (entries.length === 0) return {};

        if (
            !safeStorage.isEncryptionAvailable() ||
            (process.platform === "linux" &&
                safeStorage.getSelectedStorageBackend() === "basic_text")
        ) {
            throw new Error("Operating system secure storage is unavailable.");
        }
        const result: Record<string, string> = {};
        for (const [key, encoded] of entries) {
            try {
                const buffer = Buffer.from(encoded, "base64");
                result[key] = safeStorage.decryptString(buffer);
            } catch {
                // Skip unreadable entries.
            }
        }
        return result;
    });

    ipcMain.handle("peonyai:secret-delete", (_event, key: string): boolean => {
        const records = readEncryptedSecrets();
        if (!(key in records)) return false;
        delete records[key];
        writeEncryptedSecrets(records);
        return true;
    });
};

const registerDesktopProtocol = (): void => {
    protocol.handle(desktopScheme, (request) => {
        const url = new URL(request.url);
        const pathname = url.pathname === "/" ? "/index.html" : url.pathname;
        if (request.method !== "GET" || url.host !== desktopHost || url.username || url.password ||
            !/^(?:\/[a-zA-Z0-9_.-]+)+$/.test(pathname) ||
            pathname.split("/").some((segment) => segment === "." || segment === "..")) {
            return new Response(null, { status: 404 });
        }

        return net.fetch(pathToFileURL(join(rendererDirectory, pathname.slice(1))).href);
    });
};

const createWindow = (): void => {
    const { workAreaSize } = screen.getPrimaryDisplay();
    const window = new BrowserWindow({
        width: Math.min(1800, workAreaSize.width),
        height: Math.min(1000, workAreaSize.height),
        minWidth: Math.min(1080, workAreaSize.width),
        minHeight: Math.min(720, workAreaSize.height),
        icon: applicationIconPath,
        show: false,
        title: "Peony AI",
        backgroundColor: "#f2f3f0",
        webPreferences: {
            preload: join(__dirname, "../preload/index.cjs"),
            contextIsolation: true,
            nodeIntegration: false,
            sandbox: true,
        },
    });

    window.once("ready-to-show", () => window.show());
    window.webContents.setWindowOpenHandler(({ url }) => {
        if (url.startsWith("https://")) {
            void shell.openExternal(url);
        }

        return { action: "deny" };
    });

    if (app.isPackaged) {
        void window.loadURL(`${desktopScheme}://${desktopHost}/index.html`);
    } else if (process.env.ELECTRON_RENDERER_URL) {
        void window.loadURL(process.env.ELECTRON_RENDERER_URL);
    } else {
        void window.loadFile(join(rendererDirectory, "index.html"));
    }
};

app.whenReady().then(() => {
    app.dock?.setIcon(applicationIconPath);
    if (app.isPackaged) registerDesktopProtocol();
    registerIpcHandlers();
    createWindow();
    startLocalSidecar();

    app.on("activate", () => {
        if (BrowserWindow.getAllWindows().length === 0) {
            createWindow();
        }
    });
});

app.on("window-all-closed", () => {
    if (process.platform !== "darwin") {
        app.quit();
    }
});

app.on("before-quit", stopLocalSidecar);
