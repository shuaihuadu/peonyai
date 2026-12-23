import type { ReactElement } from "react";
import { AnimatedLogo } from "./animated-logo";

const SIZES = { sm: 32, md: 64, lg: 96 } as const;

interface LoadingProps {
    label: string;
    size?: keyof typeof SIZES;
    layout?: "inline" | "center";
    showLabel?: boolean;
}

export function Loading({ label, size = "md", layout = "center", showLabel = true }: LoadingProps): ReactElement {
    return <div className={`loading loading-${layout}`} role="status">
        <AnimatedLogo playback="repeat" size={SIZES[size]} className="loading-logo" />
        <span className={showLabel ? "loading-label" : "sr-only"}>{label}</span>
    </div>;
}
