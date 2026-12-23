import { memo, useEffect, useId, useRef, useState, useSyncExternalStore, type ReactElement } from "react";
import LOGO_LAYERS from "./logo-animations/layers.json";

const ANIMATIONS = Object.entries(import.meta.glob<string>("./logo-animations/*.svg", {
    eager: true,
    query: "?raw",
    import: "default",
})).sort(([first], [second]) => first.localeCompare(second)).map(([file, svg]) => ({ id: file.slice(-6, -4), svg }));
const DEFAULT_LOGO_DURATION_MS = 1200;
const REDUCED_MOTION = "(prefers-reduced-motion: reduce)";
const subscribeToMotion = (notify: () => void): (() => void) => {
    const media = window.matchMedia(REDUCED_MOTION);
    media.addEventListener("change", notify);
    return () => media.removeEventListener("change", notify);
};
const readReducedMotion = (): boolean => window.matchMedia(REDUCED_MOTION).matches;
const readServerMotion = (): boolean => false;

function createSvg(source: string, prefix: string): Element {
    const svg = new DOMParser().parseFromString(source, "image/svg+xml").documentElement;
    const ids = Array.from(svg.querySelectorAll("[id]"), (element) => element.id)
        .sort((first, second) => second.length - first.length);
    const replaceUrls = (value: string): string => {
        for (const id of ids) {
            for (const quote of ["", "'", '"']) {
                value = value.replaceAll(`url(${quote}#${id}${quote})`, `url(${quote}#${prefix}-${id}${quote})`);
            }
        }
        return value;
    };
    for (const element of [svg, ...svg.querySelectorAll("*")]) {
        for (const attribute of Array.from(element.attributes)) {
            let value = replaceUrls(attribute.value);
            if (attribute.localName === "id") value = `${prefix}-${value}`;
            if (attribute.localName === "href" && value.startsWith("#")) value = `#${prefix}-${value.slice(1)}`;
            if (attribute.name === "aria-labelledby") value = value.split(/\s+/).map((id) => `${prefix}-${id}`).join(" ");
            element.setAttributeNS(attribute.namespaceURI, attribute.name, value);
        }
    }
    for (const style of svg.querySelectorAll("style")) {
        const sheet = new CSSStyleSheet();
        sheet.replaceSync(style.textContent ?? "");
        const scopeRules = (rules: CSSRuleList): void => {
            for (const rule of Array.from(rules)) {
                if (rule instanceof CSSStyleRule) {
                    for (const id of ids) rule.selectorText = rule.selectorText.replaceAll(`#${id}`, `#${prefix}-${id}`);
                }
                if (rule instanceof CSSStyleRule || rule instanceof CSSKeyframeRule) rule.style.cssText = replaceUrls(rule.style.cssText);
                if (rule instanceof CSSGroupingRule || rule instanceof CSSKeyframesRule) scopeRules(rule.cssRules);
            }
        };
        scopeRules(sheet.cssRules);
        style.textContent = Array.from(sheet.cssRules, (rule) => rule.cssText).join("\n");
    }
    for (const image of svg.querySelectorAll("image[data-logo-layer]")) {
        const index = Number(image.getAttribute("data-logo-layer"));
        image.setAttribute("href", LOGO_LAYERS[index]);
        image.removeAttribute("data-logo-layer");
    }
    svg.setAttribute("width", "100%");
    svg.setAttribute("height", "100%");
    return svg;
}

interface AnimatedLogoProps {
    playback?: "shuffle" | "repeat";
    size?: 32 | 64 | 96;
    className?: string;
}

export const AnimatedLogo = memo(function AnimatedLogo({ playback = "shuffle", size = 96, className }: AnimatedLogoProps): ReactElement {
    const reducedMotion = useSyncExternalStore(subscribeToMotion, readReducedMotion, readServerMotion);
    const [index, setIndex] = useState<number | null>(() => playback === "shuffle" ? null : Math.floor(Math.random() * ANIMATIONS.length));
    const instance = `logo-${useId().replace(/[^a-zA-Z0-9_-]/g, "-")}`;
    const container = useRef<HTMLDivElement>(null);

    useEffect(() => {
        if (reducedMotion) return;
        if (index === null) {
            const timer = window.setTimeout(() => setIndex(Math.floor(Math.random() * ANIMATIONS.length)), DEFAULT_LOGO_DURATION_MS);
            return () => window.clearTimeout(timer);
        }
        if (!container.current) return;
        container.current.replaceChildren(createSvg(ANIMATIONS[index].svg, instance));
        const animations = container.current.getAnimations({ subtree: true });
        if (animations.length === 0) return;
        let active = true;
        const play = async (): Promise<void> => {
            try {
                while (active) {
                    await Promise.all(animations.map((animation) => animation.finished));
                    if (!active) return;
                    if (playback === "shuffle") {
                        const candidate = Math.floor(Math.random() * (ANIMATIONS.length - 1));
                        setIndex(candidate >= index ? candidate + 1 : candidate);
                        return;
                    }
                    animations.forEach((animation) => { animation.currentTime = 0; animation.play(); });
                }
            } catch {
                return;
            }
        };
        void play();
        return () => { active = false; };
    }, [index, reducedMotion, playback, instance]);

    const style = { width: size, height: size, flexShrink: 0 };
    if (reducedMotion || index === null) return <img className={className} style={style} src="./logo.svg" alt="" width={size} height={size} />;
    return <div
        ref={container}
        className={className}
        style={style}
        aria-hidden="true"
        data-logo-animation={ANIMATIONS[index].id}
        data-logo-playback={playback}
    />;
});
