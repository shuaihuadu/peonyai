import {
    app,
    BrowserWindow,
    dialog,
    ipcMain,
    safeStorage,
    screen,
    shell,
} from "electron";
import { execFile, spawn, type ChildProcess } from "node:child_process";
import { randomBytes } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { createServer } from "node:net";
import { extname, isAbsolute, join } from "node:path";

declare const __PEONYAI_BUILD_NUMBER__: string;
declare const __PEONYAI_COMMIT_SHA__: string;

app.setName("Peony AI");

if (!app.isPackaged && process.env.PEONYAI_DESKTOP_DATA_DIR) {
    mkdirSync(process.env.PEONYAI_DESKTOP_DATA_DIR, { recursive: true });
    app.setPath("userData", process.env.PEONYAI_DESKTOP_DATA_DIR);
}

let localSidecarUrl = process.env.PEONYAI_HOST_URL || "http://127.0.0.1:7845";
let localSidecarToken = process.env.PEONYAI_HOST_TOKEN || "";

const applicationIconPath = app.isPackaged
    ? join(__dirname, "../renderer/logo.png")
    : join(__dirname, "../../public/logo.png");
let localSidecarProcess: ChildProcess | null = null;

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

const allocateFreePort = async (): Promise<number> =>
    new Promise((resolve, reject) => {
        const server = createServer();
        server.unref();
        server.on("error", reject);
        server.listen(0, "127.0.0.1", () => {
            const address = server.address();
            if (!address || typeof address === "string") {
                server.close();
                reject(new Error("Failed to allocate local port."));
                return;
            }
            const port = address.port;
            server.close(() => resolve(port));
        });
    });

const startLocalSidecar = async (): Promise<void> => {
    if (!app.isPackaged) return;

    const port = await allocateFreePort();
    localSidecarUrl = `http://127.0.0.1:${port}`;
    localSidecarToken = randomBytes(24).toString("hex");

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
        throw new Error("PeonyAI local host or database migrator is missing.");
    }
    const environment = {
        ...process.env,
        PEONYAI_HOST_URL: localSidecarUrl,
        PEONYAI_HOST_TOKEN: localSidecarToken,
        PEONYAI_DATA_DIR: app.getPath("userData"),
    };
    await new Promise<void>((resolve, reject) => {
        execFile(
            migratorPath,
            [],
            { env: environment, timeout: 120_000 },
            (error) => {
                if (error) {
                    reject(new Error("PeonyAI database migration failed."));
                } else {
                    resolve();
                }
            },
        );
    });

    localSidecarProcess = spawn(executablePath, [], {
        env: environment,
        stdio: "ignore",
    });

    for (let attempt = 0; attempt < 60; attempt += 1) {
        try {
            const response = await fetch(`${localSidecarUrl}/health`);
            if (response.ok) return;
        } catch {
            // Wait for the embedded .NET 11 host to bind.
        }
        await new Promise((resolve) => setTimeout(resolve, 100));
    }

    throw new Error("PeonyAI local host failed to start.");
};

const stopLocalSidecar = (): void => {
    if (!localSidecarProcess?.pid) return;
    localSidecarProcess.kill("SIGTERM");
    localSidecarProcess = null;
};

const registerIpcHandlers = (): void => {
    ipcMain.handle("peonyai:app-metadata", () => ({
        version: app.getVersion(),
        buildNumber: __PEONYAI_BUILD_NUMBER__ || null,
        commit: __PEONYAI_COMMIT_SHA__ || null,
    }));

    ipcMain.handle("peonyai:host-connection", () => ({
        baseUrl: localSidecarUrl,
        token: localSidecarToken || null,
    }));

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
                const response = await fetch(`${localSidecarUrl}/api/tasks/${encodeURIComponent(taskId)}/artifacts/${encodeURIComponent(artifactId)}?preview=false`, {
                    headers: { "X-PeonyAI-Token": localSidecarToken },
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
        if (
            !safeStorage.isEncryptionAvailable() ||
            (process.platform === "linux" &&
                safeStorage.getSelectedStorageBackend() === "basic_text")
        ) {
            throw new Error("Operating system secure storage is unavailable.");
        }
        const records = readEncryptedSecrets();
        const result: Record<string, string> = {};
        for (const [key, encoded] of Object.entries(records)) {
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

    if (process.env.ELECTRON_RENDERER_URL) {
        void window.loadURL(process.env.ELECTRON_RENDERER_URL);
    } else {
        void window.loadFile(join(__dirname, "../renderer/index.html"));
    }
};

app.whenReady().then(async () => {
    app.dock?.setIcon(applicationIconPath);
    await startLocalSidecar();
    registerIpcHandlers();
    createWindow();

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
