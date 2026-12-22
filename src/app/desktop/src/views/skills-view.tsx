import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { connectionTestFailureDetail, resources } from "../shared/i18n/resources";
import { viewCopy } from "../shared/i18n/view-copy";
import { hostClient, type McpTestResult, type McpTransportType } from "../shared/network/host-client";
import { useAppStore, type SkillsSection } from "../stores/app-store";

export function SkillsView() {
  const queryClient = useQueryClient();
  const { locale, skillsSection, setSkillsSection, showToast } = useAppStore();
  const t = resources[locale];
  const copy = viewCopy[locale];

  const [newPath, setNewPath] = useState("");
  const [creatingMcp, setCreatingMcp] = useState(false);
  const [mcpName, setMcpName] = useState("");
  const [mcpType, setMcpType] = useState<McpTransportType>("Stdio");
  const [mcpEndpoint, setMcpEndpoint] = useState("");
  const [mcpResults, setMcpResults] = useState<Partial<Record<string, McpTestResult | null>>>({});

  const skillsQuery = useQuery({ queryKey: ["skills"], queryFn: hostClient.listSkills });
  const pathsQuery = useQuery({ queryKey: ["skill-paths"], queryFn: hostClient.listSkillPaths });
  const toolsQuery = useQuery({ queryKey: ["tools"], queryFn: hostClient.listTools });
  const mcpQuery = useQuery({ queryKey: ["mcp"], queryFn: hostClient.listMcpServers });

  const skills = skillsQuery.data ?? [];
  const skillPaths = pathsQuery.data ?? [];
  const tools = toolsQuery.data ?? [];
  const mcpServers = mcpQuery.data ?? [];

  const navItems: Array<{ id: SkillsSection; label: string }> = [
    { id: "skills", label: t.skills.navSkills },
    { id: "paths", label: t.skills.navPaths },
    { id: "tools", label: t.skills.navTools },
    { id: "mcp", label: t.skills.navMcp },
    { id: "connectors", label: t.skills.navConnectors },
  ];

  const handleAddPath = async (explicitPath?: string) => {
    const trimmed = (explicitPath ?? newPath).trim();
    if (!trimmed) return;
    try {
      await hostClient.addSkillPath(trimmed);
      setNewPath("");
      await queryClient.invalidateQueries({ queryKey: ["skill-paths"] });
      await queryClient.invalidateQueries({ queryKey: ["skills"] });
      showToast(copy.skills.pathAdded(trimmed));
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  const handleBrowseSkillPath = async () => {
    try {
      let picked: string | null = null;
      if (window.peonyai?.selectDirectory) {
        picked = await window.peonyai.selectDirectory();
      } else {
        picked = window.prompt(copy.skills.pathPrompt, newPath)?.trim() || null;
      }
      if (!picked) return;
      await handleAddPath(picked);
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  const handleSaveMcp = async () => {
    if (!mcpName.trim() || !mcpEndpoint.trim()) {
      showToast(copy.skills.mcpRequired);
      return;
    }
    try {
      await hostClient.saveMcpServer({
        id: "",
        name: mcpName.trim(),
        transportType: mcpType,
        endpoint: mcpEndpoint.trim(),
        enabled: true,
      });
      setMcpName("");
      setMcpEndpoint("");
      setCreatingMcp(false);
      await queryClient.invalidateQueries({ queryKey: ["mcp"] });
      showToast(copy.skills.mcpSaved);
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  return (
    <section className="settings-view">
      <aside className="settings-sidebar">
        <div className="sidebar-header">
          <span className="sidebar-title">{t.skills.title}</span>
        </div>
        <div className="settings-nav-list">
          {navItems.map((item) => (
            <button
              key={item.id}
              className={`settings-nav-item ${skillsSection === item.id ? "active" : ""}`}
              type="button"
              onClick={() => setSkillsSection(item.id)}
            >
              {item.label}
            </button>
          ))}
        </div>
      </aside>

      <div className="page-scroll">
        <div className="page-container">
          {skillsSection === "skills" && (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.skills.navSkills}</h2>
                  <p>
                    {copy.skills.discovered(skillPaths.filter((path) => path.enabled).length, skills.length)}
                  </p>
                </div>
                <div className="row-actions">
                  <button
                    className="btn-secondary"
                    type="button"
                    onClick={() => setSkillsSection("paths")}
                  >
                    {copy.skills.managePaths}
                  </button>
                  <button
                    className="btn-primary"
                    type="button"
                    onClick={async () => {
                      const refreshed = await hostClient.rescanSkills();
                      await queryClient.invalidateQueries({ queryKey: ["skills"] });
                      showToast(copy.skills.scanComplete(refreshed.length));
                    }}
                  >
                    {t.common.rescan}
                  </button>
                </div>
              </div>
              {skills.length === 0 ? (
                <div className="empty-drawer">
                  {copy.skills.emptySkills}
                </div>
              ) : (
                skills.map((skill) => (
                  <div key={skill.id} className="pref-row">
                    <div>
                      <h4>{skill.name}</h4>
                      <p>{skill.description}</p>
                    </div>
                    <button
                      className="btn-secondary"
                      type="button"
                      onClick={async () => {
                        await hostClient.toggleSkill(skill.id, !skill.enabled);
                        await queryClient.invalidateQueries({ queryKey: ["skills"] });
                      }}
                    >
                      {skill.enabled ? t.common.enabled : t.common.disabled}
                    </button>
                  </div>
                ))
              )}
            </>
          )}

          {skillsSection === "paths" && (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.skills.navPaths}</h2>
                  <p>{copy.skills.pathsDescription}</p>
                </div>
              </div>
              <div className="studio-group">
                <h3 className="studio-group-title">{copy.skills.configuredPaths}</h3>
                <div className="path-add-bar" style={{ gridTemplateColumns: "minmax(0, 1fr) auto auto" }}>
                  <input
                    className="form-input"
                    value={newPath}
                    placeholder={copy.skills.pathPlaceholder}
                    onChange={(e) => setNewPath(e.target.value)}
                  />
                  <button className="btn-secondary" type="button" onClick={() => void handleBrowseSkillPath()}>
                    {copy.common.chooseDirectory}
                  </button>
                  <button className="btn-primary" type="button" onClick={() => void handleAddPath()}>
                    + {t.common.add}
                  </button>
                </div>
                {skillPaths.map((sp) => (
                  <div key={sp.id} className="path-row">
                    <div className="path-row-left">
                      <span className="path-code">{sp.path}</span>
                      <span className="path-meta">{sp.builtIn ? copy.skills.builtInPath : copy.skills.customPath}</span>
                    </div>
                    <div className="row-actions">
                      <button
                        className="btn-secondary"
                        type="button"
                        onClick={async () => {
                          await hostClient.toggleSkillPath(sp.id, !sp.enabled);
                          await queryClient.invalidateQueries({ queryKey: ["skill-paths"] });
                        }}
                      >
                        {sp.enabled ? t.common.enabled : t.common.disabled}
                      </button>
                      {!sp.builtIn && (
                        <button
                          className="btn-ghost-danger"
                          type="button"
                          onClick={async () => {
                            await hostClient.deleteSkillPath(sp.id);
                            await queryClient.invalidateQueries({ queryKey: ["skill-paths"] });
                            showToast(copy.skills.pathRemoved(sp.path));
                          }}
                        >
                          {t.common.remove}
                        </button>
                      )}
                    </div>
                  </div>
                ))}
              </div>
            </>
          )}

          {skillsSection === "tools" && (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.skills.navTools}</h2>
                  <p>{copy.skills.toolsDescription}</p>
                </div>
              </div>
              {tools.length === 0 ? (
                <div className="empty-drawer">{copy.skills.emptyTools}</div>
              ) : (
                tools.map((tool) => (
                  <div key={tool.id} className="pref-row">
                    <div>
                      <h4>{tool.name}</h4>
                      <p>{tool.description}</p>
                    </div>
                    <button
                      className="btn-secondary"
                      type="button"
                      onClick={async () => {
                        await hostClient.toggleTool(tool.id, !tool.enabled);
                        await queryClient.invalidateQueries({ queryKey: ["tools"] });
                      }}
                    >
                      {tool.enabled ? t.common.enabled : t.common.disabled}
                    </button>
                  </div>
                ))
              )}
            </>
          )}

          {skillsSection === "mcp" && (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.skills.navMcp}</h2>
                  <p>{copy.skills.mcpDescription}</p>
                </div>
                {!creatingMcp && (
                  <button className="btn-primary" type="button" onClick={() => setCreatingMcp(true)}>
                    {copy.skills.addMcp}
                  </button>
                )}
              </div>

              {creatingMcp && (
                <div className="studio-group">
                  <div className="section-bar">
                    <h3 className="studio-group-title">{copy.skills.mcpFormTitle}</h3>
                    <button className="btn-secondary" type="button" onClick={() => setCreatingMcp(false)}>
                      {t.common.cancel}
                    </button>
                  </div>
                  <div className="form-grid">
                    <div className="form-field">
                      <label htmlFor="mcp-server-name">{copy.skills.mcpName}</label>
                      <input
                        id="mcp-server-name"
                        className="form-input"
                        value={mcpName}
                        placeholder={copy.skills.mcpNamePlaceholder}
                        onChange={(e) => setMcpName(e.target.value)}
                      />
                    </div>
                    <div className="form-field">
                      <label htmlFor="mcp-transport">{copy.skills.mcpTransport}</label>
                      <select
                        id="mcp-transport"
                        className="form-select"
                        value={mcpType}
                        onChange={(e) => setMcpType(e.target.value as McpTransportType)}
                      >
                        <option value="Stdio">{copy.skills.stdio}</option>
                        <option value="Http">{copy.skills.http}</option>
                      </select>
                    </div>
                  </div>
                  <div className="form-field">
                    <label htmlFor="mcp-endpoint">{copy.skills.mcpEndpoint}</label>
                    <input
                      id="mcp-endpoint"
                      className="form-input"
                      value={mcpEndpoint}
                      placeholder={copy.skills.mcpEndpointPlaceholder}
                      onChange={(e) => setMcpEndpoint(e.target.value)}
                    />
                  </div>
                  <div className="profile-actions">
                    <button className="btn-primary" type="button" onClick={() => void handleSaveMcp()}>
                      {t.common.save}
                    </button>
                  </div>
                </div>
              )}

              {mcpServers.length === 0 ? (
                <div className="empty-drawer">{copy.skills.emptyMcp}</div>
              ) : (
                mcpServers.map((m) => {
                  const result = mcpResults[m.id];
                  return (
                  <div key={m.id} className="path-row">
                    <div className="path-row-left">
                      <div className="schedule-title-row">
                        <strong>{m.name}</strong>
                        <span className="mini-pill">{m.transportType === "Stdio" ? copy.skills.stdio : copy.skills.http}</span>
                        <span className={`badge ${m.enabled ? "badge-added" : "badge-restored"}`}>
                          {m.enabled ? t.common.enabled : t.common.disabled}
                        </span>
                      </div>
                      <span className="path-code">{m.endpoint}</span>
                      {result?.success && (
                        <div role="status">
                          {result.toolNames.length > 0 ? (
                            <><strong>{t.skills.mcpDiscoveredTools}</strong><ul>{result.toolNames.map((name) => <li key={name}>{name}</li>)}</ul></>
                          ) : t.skills.mcpNoTools}
                        </div>
                      )}
                    </div>
                    <div className="row-actions">
                      <button
                        className="btn-secondary"
                        type="button"
                        disabled={result === null}
                        onClick={async () => {
                          setMcpResults((current) => ({ ...current, [m.id]: null }));
                          try {
                            const result = await hostClient.testMcpServer(m.id);
                            setMcpResults((current) => ({ ...current, [m.id]: result }));
                            const messages = resources[useAppStore.getState().locale].skills;
                            showToast(result.success
                              ? `${m.name}: ${messages.mcpConnected}`
                              : `${m.name}: ${messages.mcpConnectionFailed} ${connectionTestFailureDetail(messages.mcpFailureDetails, result.errorCode)}`);
                          } catch (error) {
                            setMcpResults((current) => ({ ...current, [m.id]: undefined }));
                            showToast(error instanceof Error ? error.message : String(error));
                          }
                        }}
                      >
                        {result === null ? t.skills.mcpTesting : t.common.test}
                      </button>
                      <button
                        className="btn-secondary"
                        type="button"
                        onClick={async () => {
                          await hostClient.saveMcpServer({ ...m, enabled: !m.enabled });
                          await queryClient.invalidateQueries({ queryKey: ["mcp"] });
                        }}
                      >
                        {m.enabled ? t.common.enabled : t.common.disabled}
                      </button>
                      <button
                        className="btn-ghost-danger"
                        type="button"
                        onClick={async () => {
                          await hostClient.deleteMcpServer(m.id);
                          await queryClient.invalidateQueries({ queryKey: ["mcp"] });
                          showToast(copy.skills.removedMcp(m.name));
                        }}
                      >
                        {t.common.remove}
                      </button>
                    </div>
                  </div>
                  );
                })
              )}
            </>
          )}

          {skillsSection === "connectors" && (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.skills.navConnectors}</h2>
                  <p>{copy.skills.connectionsDescription}</p>
                </div>
              </div>
              <div className="empty-drawer">{copy.skills.emptyConnections}</div>
            </>
          )}
        </div>
      </div>
    </section>
  );
}
