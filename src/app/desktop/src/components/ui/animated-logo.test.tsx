import { readFileSync, readdirSync } from "node:fs";
import { renderToStaticMarkup } from "react-dom/server";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AnimatedLogo } from "./animated-logo";
import LOGO_LAYERS from "./logo-animations/layers.json";

const ANIMATION_IDS = "01 04 07 08 11 13 15 20 21 23 28 31 33 35 37 42 46 47".split(" ");

afterEach(() => vi.restoreAllMocks());

describe("AnimatedLogo", () => {
    it.each(ANIMATION_IDS.map((id, index) => [id, (index + 0.5) / ANIMATION_IDS.length] as const))("can choose effect %s for fixed replay", (id, random) => {
        vi.spyOn(Math, "random").mockReturnValue(random);
        const markup = renderToStaticMarkup(<AnimatedLogo playback="repeat" size={32} />);
        expect(markup).toContain(`data-logo-animation="${id}"`);
        expect(markup).toContain('data-logo-playback="repeat"');
        expect(markup).toContain('width:32px;height:32px');
    });

    it("ships only the selected finite animations and shares their three image layers", () => {
        const directory = new URL("./logo-animations/", import.meta.url);
        const files = readdirSync(directory).filter((file) => file.endsWith(".svg")).sort();
        expect(files).toEqual(ANIMATION_IDS.map((id) => `${id}.svg`));
        expect(new Set(LOGO_LAYERS).size).toBe(3);
        for (const file of files) {
            const svg = readFileSync(new URL(file, directory), "utf8");
            expect(svg).toContain(" 1 both");
            expect(svg).not.toContain("infinite");
            expect(svg).not.toContain("base64");
            const layers = [...svg.matchAll(/data-logo-layer="(\d+)"/g)].map((match) => Number(match[1])).sort();
            expect(layers).toEqual([0, 1, 2]);
        }
    });
});
