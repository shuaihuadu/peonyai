import { renderToStaticMarkup } from "react-dom/server";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AnimatedLogo } from "./animated-logo";

afterEach(() => vi.restoreAllMocks());

describe("AnimatedLogo", () => {
    it.each(Array.from({ length: 10 }, (_, index) => index))("can choose effect %i for fixed replay", (index) => {
        vi.spyOn(Math, "random").mockReturnValue((index + 0.5) / 10);
        const markup = renderToStaticMarkup(<AnimatedLogo playback="repeat" size={32} />);
        expect(markup).toContain(`data-logo-animation="${String(index + 1).padStart(2, "0")}"`);
        expect(markup).toContain('data-logo-playback="repeat"');
        expect(markup).toContain('width:32px;height:32px');
    });
});
