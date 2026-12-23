import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { LogoAnimation } from "./logo-animation";

describe("LogoAnimation", () => {
    it("shows the default logo before starting the new-task animation rotation", () => {
        const markup = renderToStaticMarkup(<LogoAnimation />);
        expect(markup).toContain('src="./logo.svg"');
        expect(markup).toContain('class="welcome-logo"');
        expect(markup).toContain('width:96px;height:96px');
        expect(markup).not.toContain("data-logo-animation");
    });
});
