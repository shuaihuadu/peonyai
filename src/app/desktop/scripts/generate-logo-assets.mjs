import { mkdir, readFile, readdir, unlink, writeFile } from "node:fs/promises";
import { fileURLToPath } from "node:url";
import { chromium } from "@playwright/test";

const DESKTOP = new URL("../", import.meta.url);
const PROTOTYPES = new URL("../../../../prototypes/logo/v2/", import.meta.url);
const ANIMATIONS = new URL("src/components/ui/logo-animations/", DESKTOP);
const ANIMATION_IDS = "01 04 07 08 11 13 15 20 21 23 28 31 33 35 37 42 46 47".split(" ");
const source = await readFile(new URL("app-logo.svg", PROTOTYPES), "utf8");
const logo = source.replace(/<title>[^<]*<\/title>/, "<title>Peony AI</title>")
    .replace(/^[ \t]*<path fill="[^"]+" d="M0 0H1024V1024H0Z"\/>\r?\n/m, "");
const layers = [];
const animations = new Map();
for (const id of ANIMATION_IDS) {
    const svg = await readFile(new URL(`animations/loading-${id}.svg`, PROTOTYPES), "utf8");
    animations.set(`${id}.svg`, svg.replaceAll(" infinite both", " 1 both")
        .replace(/\bhref="(data:image\/png;base64,[A-Za-z0-9+/=]+)"/g, (_, layer) => {
            let index = layers.indexOf(layer);
            if (index === -1) index = layers.push(layer) - 1;
            return `data-logo-layer="${index}"`;
        }));
}

await mkdir(ANIMATIONS, { recursive: true });
await writeFile(new URL("public/logo.svg", DESKTOP), logo);
for (const [file, svg] of animations) {
    await writeFile(new URL(file, ANIMATIONS), svg);
}
await writeFile(new URL("layers.json", ANIMATIONS), `${JSON.stringify(layers, null, 2)}\n`);
for (const file of await readdir(ANIMATIONS)) {
    if (/^\d{2}\.svg$/.test(file) && !animations.has(file)) await unlink(new URL(file, ANIMATIONS));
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
console.log(`Generated Logo v2, ${animations.size} finite animations and two 1024px platform icons.`);