import { memo, useEffect, useRef, useState, useSyncExternalStore, type ReactElement } from "react";

const ANIMATIONS = Object.entries(import.meta.glob<string>("./logo-animations/*.svg", {
    eager: true,
    query: "?raw",
    import: "default",
})).sort(([first], [second]) => first.localeCompare(second)).map(([, svg]) => svg);
const REDUCED_MOTION = "(prefers-reduced-motion: reduce)";
const subscribeToMotion = (notify: () => void): (() => void) => {
    const media = window.matchMedia(REDUCED_MOTION);
    media.addEventListener("change", notify);
    return () => media.removeEventListener("change", notify);
};
const readReducedMotion = (): boolean => window.matchMedia(REDUCED_MOTION).matches;
const readServerMotion = (): boolean => false;

export const LogoAnimation = memo(function LogoAnimation(): ReactElement {
    const reducedMotion = useSyncExternalStore(subscribeToMotion, readReducedMotion, readServerMotion);
    const [index, setIndex] = useState(() => Math.floor(Math.random() * ANIMATIONS.length));
    const container = useRef<HTMLDivElement>(null);

    useEffect(() => {
        if (reducedMotion || !container.current) return;
        const animations = container.current.getAnimations({ subtree: true });
        if (animations.length === 0) return;
        let active = true;
        void Promise.all(animations.map((animation) => animation.finished)).then(() => {
            if (!active) return;
            const candidate = Math.floor(Math.random() * (ANIMATIONS.length - 1));
            setIndex(candidate >= index ? candidate + 1 : candidate);
        }, () => undefined);
        return () => {
            active = false;
        };
    }, [index, reducedMotion]);

    if (reducedMotion) {
        return <img className="welcome-logo" src="./logo.svg" alt="" width="96" height="96" />;
    }
    return <div
        key={index}
        ref={container}
        className="welcome-logo"
        aria-hidden="true"
        data-logo-animation={String(index + 1).padStart(2, "0")}
        dangerouslySetInnerHTML={{ __html: ANIMATIONS[index] }}
    />;
});
