import { execFileSync } from "node:child_process";
import { rmSync, mkdirSync, existsSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const scriptDir = dirname(fileURLToPath(import.meta.url));
const desktopDir = resolve(scriptDir, "..");
const repoRoot = resolve(desktopDir, "../../..");
const hostProject = join(repoRoot, "src", "webapi", "PeonyAI.Api", "PeonyAI.Api.csproj");
const migratorProject = join(repoRoot, "src", "providers", "persistence", "PeonyAI.Migrator", "PeonyAI.Migrator.csproj");
const outputDir = join(desktopDir, "resources", "local-host");

function inferDefaultRid() {
  if (process.platform === "win32") return "win-x64";
  if (process.platform === "darwin") {
    return process.arch === "arm64" ? "osx-arm64" : "osx-x64";
  }
  return "linux-x64";
}

function parseRidArg(argv) {
  const idx = argv.indexOf("--rid");
  if (idx >= 0 && argv[idx + 1]) {
    return argv[idx + 1];
  }
  return inferDefaultRid();
}

const rid = parseRidArg(process.argv.slice(2));
const allowedRids = new Set(["win-x64", "osx-arm64", "osx-x64", "linux-x64"]);
if (!allowedRids.has(rid)) {
  console.error(`Unsupported RID '${rid}'. Expected one of: ${[...allowedRids].join(", ")}`);
  process.exit(1);
}

if (existsSync(outputDir)) {
  rmSync(outputDir, { recursive: true, force: true });
}
mkdirSync(outputDir, { recursive: true });

console.log(`Publishing self-contained PeonyAI local host for ${rid}...`);
execFileSync(
  "dotnet",
  [
    "publish",
    hostProject,
    "-c",
    "Release",
    "-r",
    rid,
    "--self-contained",
    "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:DebugType=none",
    "-p:DebugSymbols=false",
    "-o",
    outputDir,
  ],
  { stdio: "inherit", cwd: repoRoot },
);

const expectedExe = join(outputDir, rid.startsWith("win-") ? "PeonyAI.Api.exe" : "PeonyAI.Api");
if (!existsSync(expectedExe)) {
  console.error(`Expected published host binary not found: ${expectedExe}`);
  process.exit(1);
}

console.log(`Local host ready: ${expectedExe}`);

const migratorOutputDir = join(outputDir, "migrator");
console.log(`Publishing self-contained PeonyAI database migrator for ${rid}...`);
execFileSync(
  "dotnet",
  [
    "publish",
    migratorProject,
    "-c",
    "Release",
    "-r",
    rid,
    "--self-contained",
    "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:DebugType=none",
    "-p:DebugSymbols=false",
    "-o",
    migratorOutputDir,
  ],
  { stdio: "inherit", cwd: repoRoot },
);
const expectedMigrator = join(migratorOutputDir, rid.startsWith("win-") ? "PeonyAI.Migrator.exe" : "PeonyAI.Migrator");
if (!existsSync(expectedMigrator)) {
  console.error(`Expected published migrator binary not found: ${expectedMigrator}`);
  process.exit(1);
}
console.log(`Database migrator ready: ${expectedMigrator}`);
