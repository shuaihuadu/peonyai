import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { Loading } from "./loading";

describe("Loading", () => {
    it("defaults to a centered 64px repeating decorative logo and one status label", () => {
        const markup = renderToStaticMarkup(<Loading label="正在加载任务…" />);
        expect(markup).toContain('class="loading loading-center"');
        expect(markup).toContain('width:64px;height:64px');
        expect(markup).toContain('data-logo-playback="repeat"');
        expect(markup).toContain('aria-hidden="true"');
        expect(markup.match(/role="status"/g)).toHaveLength(1);
        expect(markup).toContain('class="loading-label">正在加载任务…</span>');
    });

    it.each(["sm", "md", "lg"] as const)("renders the fixed %s size inline with an accessible hidden label", (size) => {
        const pixels = { sm: 32, md: 64, lg: 96 }[size];
        const markup = renderToStaticMarkup(<Loading label="Loading tasks…" size={size} layout="inline" showLabel={false} />);
        expect(markup).toContain('class="loading loading-inline"');
        expect(markup).toContain(`width:${pixels}px;height:${pixels}px`);
        expect(markup).toContain('class="sr-only">Loading tasks…</span>');
    });
});
