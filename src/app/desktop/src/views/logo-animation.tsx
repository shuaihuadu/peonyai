import { memo, type ReactElement } from "react";
import { AnimatedLogo } from "../components/ui/animated-logo";

export const LogoAnimation = memo(function LogoAnimation(): ReactElement {
    return <AnimatedLogo className="welcome-logo" size={96} playback="shuffle" />;
});
