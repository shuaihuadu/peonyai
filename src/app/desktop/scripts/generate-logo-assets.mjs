import { mkdir, readFile, writeFile } from "node:fs/promises";
import { fileURLToPath } from "node:url";
import { chromium } from "@playwright/test";

const DESKTOP = new URL("../", import.meta.url);
const PROTOTYPES = new URL("../../../../prototypes/logo/", import.meta.url);
const ANIMATIONS = new URL("src/components/ui/logo-animations/", DESKTOP);
const source = await readFile(new URL("app-logo.svg", PROTOTYPES), "utf8");
const logo = source.replace("P · 单曲", "Peony AI");

await mkdir(ANIMATIONS, { recursive: true });
await writeFile(new URL("public/logo.svg", DESKTOP), logo);
for (let index = 1; index <= 10; index++) {
    const id = String(index).padStart(2, "0");
    const svg = await readFile(new URL(`animations/${id}.svg`, PROTOTYPES), "utf8");
    await writeFile(new URL(`${id}.svg`, ANIMATIONS), svg
        .replace(" infinite;", " 1 both;")
        .replaceAll("#5a45c6", "currentColor"));
}

const browser = await chromium.launch(process.env.PEONYAI_BROWSER_PATH
    ? { executablePath: process.env.PEONYAI_BROWSER_PATH }
    : {});
try {
    const page = await browser.newPage({ viewport: { width: 1024, height: 1024 }, deviceScaleFactor: 1 });
    await page.setContent(`<style>body{margin:0}svg{display:block;width:1024px;height:1024px}</style>${logo}`);
    await page.screenshot({ path: fileURLToPath(new URL("public/logo.png", DESKTOP)), omitBackground: true });
    await page.setContent(`<style>
        body{margin:0;width:1024px;height:1024px;display:grid;place-items:center}
        .icon{width:824px;height:824px;border-radius:190px;background:linear-gradient(#fff,#eeedf6);
            box-shadow:0 12px 24px #19142e33;display:grid;place-items:center}
        svg{display:block;width:824px;height:824px}
        </style><div class="icon">${logo}</div>`);
    await page.screenshot({ path: fileURLToPath(new URL("public/logo-mac.png", DESKTOP)), omitBackground: true });
} finally {
    await browser.close();
}
console.log("Generated static P, ten finite animations and two 1024px platform icons.");