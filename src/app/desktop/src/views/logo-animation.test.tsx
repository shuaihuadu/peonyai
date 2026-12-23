import { readFileSync, readdirSync } from "node:fs";
import { renderToStaticMarkup } from "react-dom/server";
import { afterEach, describe, expect, it, vi } from "vitest";
import { LogoAnimation } from "./logo-animation";

afterEach(() => vi.restoreAllMocks());

describe("LogoAnimation", () => {
    it.each(Array.from({ length: 10 }, (_, index) => index))("can initially select animation %i", (index) => {
        vi.spyOn(Math, "random").mockReturnValue((index + 0.5) / 10);
        const markup = renderToStaticMarkup(<LogoAnimation />);
        expect(markup).toContain(`data-logo-animation="${String(index + 1).padStart(2, "0")}"`);
        expect(markup).toContain('data-logo-playback="shuffle"');
        expect(markup).toContain('width:96px;height:96px');
        expect(markup).toContain('aria-hidden="true"');
    });

    it("ships ten finite three-second animations with the same static P", () => {
        const directory = new URL("../components/ui/logo-animations/", import.meta.url);
        const files = readdirSync(directory).sort();
        expect(files).toEqual(Array.from({ length: 10 }, (_, index) => `${String(index + 1).padStart(2, "0")}.svg`));
        const logo = readFileSync(new URL("../../public/logo.svg", import.meta.url), "utf8");
        const path = logo.match(/<path d="([^"]+)"/)?.[1];
        expect(path).toBeDefined();
        for (const file of files) {
            const svg = readFileSync(new URL(file, directory), "utf8");
            expect(svg).toContain(`d="${path}"`);
            expect(svg).toContain("calc(3s * var(--pace,1)) cubic-bezier(.4,0,.2,1) 1 both;");
            expect(svg).not.toContain("infinite");
            expect(svg).toContain("prefers-reduced-motion:reduce");
            expect(svg).toContain('stroke="currentColor"');
        }
    });
});
