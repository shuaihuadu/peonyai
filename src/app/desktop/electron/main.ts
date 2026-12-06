import { app, BrowserWindow, dialog, ipcMain, shell } from "electron";
import { spawn, type ChildProcess } from "node:child_process";
import { join } from "node:path";

declare const __PEONYAI_BUILD_NUMBER__: string;
declare const __PEONYAI_COMMIT_SHA__: string;

app.setName("Peony AI");

const localSidecarUrl = "http://127.0.0.1:7845";
const applicationIconPath = app.isPackaged
    ? join(__dirname, "../renderer/logo.png")
    : join(__dirname, "../../public/logo.png");
let localSidecarProcess: ChildProcess | null = null;

const startLocalSidecar = async (): Promise<void> => {
    if (!app.isPackaged) return;

    const executableName =
        process.platform === "win32" ? "PeonyAI.exe" : "PeonyAI";
    const executablePath = join(
        process.resourcesPath,
        "local-host",
        executableName,
    );

    localSidecarProcess = spawn(executablePath, [], {
        env: {
            ...process.env,
            ASPNETCORE_URLS: localSidecarUrl,
        },
        stdio: "ignore",
    });

    for (let attempt = 0; attempt < 50; attempt += 1) {
        try {
            const response = await fetch(`${localSidecarUrl}/healthz`);
            if (response.ok) return;
        } catch {
            // Wait for the self-contained local host to bind.
        }

        await new Promise((resolve) => setTimeout(resolve, 100));
    }

    throw new Error("PeonyAI sidecar failed to start.");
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

    ipcMain.handle("peonyai:select-directory", async (): Promise<string | null> => {
        const result = await dialog.showOpenDialog({
            properties: ["openDirectory", "createDirectory"],
        });
        if (result.canceled || result.filePaths.length === 0) {
            return null;
        }
        return result.filePaths[0];
    });

    ipcMain.handle("peonyai:open-external", async (_event, url: string): Promise<void> => {
        if (url.startsWith("https://") || url.startsWith("http://")) {
            await shell.openExternal(url);
        }
    });
};

const createWindow = (): void => {
    const window = new BrowserWindow({
        width: 1440,
        height: 920,
        minWidth: 1080,
        minHeight: 720,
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
