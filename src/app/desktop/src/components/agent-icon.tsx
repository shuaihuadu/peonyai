interface AgentIconProps {
  agentId: string;
  displayName: string;
  accentColor: string;
  size?: number;
}

const OFFICIAL_ICON_PATHS: Record<string, string> = {
  peony: "./logo.png",
  "peony-agent": "./logo.png",
  "claude-code": "./icons/agents/claude-code.svg",
  codex: "./icons/agents/codex.svg",
  "github-copilot": "./icons/agents/github-copilot.svg",
  antigravity: "./icons/agents/antigravity.svg",
  "pi-agent": "./icons/agents/pi-agent.svg",
  acp: "./icons/agents/acp.png",
};

const initialsOf = (name: string): string => {
  const trimmed = name.trim();
  if (!trimmed) return "P";
  return /^[a-zA-Z]/.test(trimmed) ? trimmed.slice(0, 2).toUpperCase() : trimmed.slice(0, 1);
};

export function AgentIcon({ agentId, displayName, accentColor, size = 38 }: AgentIconProps) {
  const iconSrc = OFFICIAL_ICON_PATHS[agentId.toLowerCase()];

  if (iconSrc) {
    const imgSize = Math.round(size * 0.66);
    return (
      <span
        className="agent-badge-avatar agent-brand-icon"
        style={{
          width: size,
          height: size,
          background: "#ffffff",
          border: "1px solid var(--border)",
        }}
        title={displayName}
      >
        <img
          src={iconSrc}
          alt={displayName}
          style={{ width: imgSize, height: imgSize, objectFit: "contain", display: "block" }}
        />
      </span>
    );
  }

  return (
    <span
      className="agent-badge-avatar"
      style={{ width: size, height: size, background: accentColor }}
    >
      {initialsOf(displayName)}
    </span>
  );
}
