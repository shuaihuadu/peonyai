import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { resources } from "../shared/i18n/resources";
import { hostClient, type McpTransportType } from "../shared/network/host-client";
import { useAppStore, type SkillsSection } from "../stores/app-store";

export function SkillsView() {
  const queryClient = useQueryClient();
  const { locale, skillsSection, setSkillsSection, showToast } = useAppStore();
  const t = resources[locale];

  const [newPath, setNewPath] = useState("");
  const [creatingMcp, setCreatingMcp] = useState(false);
  const [mcpName, setMcpName] = useState("");
  const [mcpType, setMcpType] = useState<McpTransportType>("Stdio");
  const [mcpEndpoint, setMcpEndpoint] = useState("");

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
      showToast(`已添加技能目录：${trimmed}`);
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
        picked = window.prompt("请输入本地技能目录绝对路径：", newPath)?.trim() || null;
      }
      if (!picked) return;
      await handleAddPath(picked);
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  const handleSaveMcp = async () => {
    if (!mcpName.trim() || !mcpEndpoint.trim()) {
      showToast("请填写 MCP 服务名称与命令/地址");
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
      showToast("已保存 MCP 服务");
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
                    已从 {skillPaths.filter((p) => p.enabled).length} 个技能目录中发现 {skills.length} 项本地技能
                  </p>
                </div>
                <div className="row-actions">
                  <button
                    className="btn-secondary"
                    type="button"
                    onClick={() => setSkillsSection("paths")}
                  >
                    管理技能目录
                  </button>
                  <button
                    className="btn-primary"
                    type="button"
                    onClick={async () => {
                      const refreshed = await hostClient.rescanSkills();
                      await queryClient.invalidateQueries({ queryKey: ["skills"] });
                      showToast(`扫描完成，发现 ${refreshed.length} 项技能`);
                    }}
                  >
                    {t.common.rescan}
                  </button>
                </div>
              </div>
              {skills.length === 0 ? (
                <div className="empty-drawer">
                  尚未在已启用的技能目录中发现 SKILL.md，可在「技能目录」中添加更多本地路径。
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
                  <p>配置一个或多个本地 Skill 目录路径，支持单独启用、停用与移除</p>
                </div>
              </div>
              <div className="studio-group">
                <h3 className="studio-group-title">已配置的本地路径</h3>
                <div className="path-add-bar" style={{ gridTemplateColumns: "minmax(0, 1fr) auto auto" }}>
                  <input
                    className="form-input"
                    value={newPath}
                    placeholder="点击右侧「选择目录」，或粘贴本地技能目录路径（如 ~/.agents/skills）"
                    onChange={(e) => setNewPath(e.target.value)}
                  />
                  <button className="btn-secondary" type="button" onClick={() => void handleBrowseSkillPath()}>
                    选择目录
                  </button>
                  <button className="btn-primary" type="button" onClick={() => void handleAddPath()}>
                    + {t.common.add}
                  </button>
                </div>
                {skillPaths.map((sp) => (
                  <div key={sp.id} className="path-row">
                    <div className="path-row-left">
                      <span className="path-code">{sp.path}</span>
                      <span className="path-meta">{sp.builtIn ? "默认目录" : "自定义目录"}</span>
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
                            showToast(`已移除路径：${sp.path}`);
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
                  <p>管理系统内置 Tools 的注册与开关（具体内置工具将随后续迭代持续扩展）</p>
                </div>
              </div>
              {tools.length === 0 ? (
                <div className="empty-drawer">系统内置工具框架已就绪，后续迭代开发的新内置工具将自动出现在这里。</div>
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
                  <p>接入本地进程（Stdio）或远程地址（HTTP / SSE）MCP 工具服务</p>
                </div>
                {!creatingMcp && (
                  <button className="btn-primary" type="button" onClick={() => setCreatingMcp(true)}>
                    + 添加 MCP
                  </button>
                )}
              </div>

              {creatingMcp && (
                <div className="studio-group">
                  <div className="section-bar">
                    <h3 className="studio-group-title">添加 MCP 服务</h3>
                    <button className="btn-secondary" type="button" onClick={() => setCreatingMcp(false)}>
                      {t.common.cancel}
                    </button>
                  </div>
                  <div className="form-grid">
                    <div className="form-field">
                      <label>服务名称</label>
                      <input
                        className="form-input"
                        value={mcpName}
                        placeholder="例如：本地文件系统 MCP"
                        onChange={(e) => setMcpName(e.target.value)}
                      />
                    </div>
                    <div className="form-field">
                      <label>接入方式</label>
                      <select
                        className="form-select"
                        value={mcpType}
                        onChange={(e) => setMcpType(e.target.value as McpTransportType)}
                      >
                        <option value="Stdio">本地进程（Stdio）</option>
                        <option value="Http">远程地址（HTTP / SSE）</option>
                      </select>
                    </div>
                  </div>
                  <div className="form-field">
                    <label>启动命令或服务地址</label>
                    <input
                      className="form-input"
                      value={mcpEndpoint}
                      placeholder="例如：npx -y @modelcontextprotocol/server-filesystem ~/Documents"
                      onChange={(e) => setMcpEndpoint(e.target.value)}
                    />
                  </div>
                  <div className="profile-actions">
                    <span className="profile-hint">配置保存在本地 SQLite，不上传云端</span>
                    <button className="btn-primary" type="button" onClick={() => void handleSaveMcp()}>
                      {t.common.save}
                    </button>
                  </div>
                </div>
              )}

              {mcpServers.length === 0 ? (
                <div className="empty-drawer">尚未添加 MCP 服务，点击右上角「+ 添加 MCP」开始。</div>
              ) : (
                mcpServers.map((m) => (
                  <div key={m.id} className="path-row">
                    <div className="path-row-left">
                      <div className="schedule-title-row">
                        <strong>{m.name}</strong>
                        <span className="mini-pill">{String(m.transportType)}</span>
                        <span className={`badge ${m.enabled ? "badge-added" : "badge-restored"}`}>
                          {m.enabled ? t.common.enabled : t.common.disabled}
                        </span>
                      </div>
                      <span className="path-code">{m.endpoint}</span>
                    </div>
                    <div className="row-actions">
                      <button
                        className="btn-secondary"
                        type="button"
                        onClick={async () => {
                          const res = await hostClient.testMcpServer(m.id);
                          showToast(
                            res.success
                              ? `${m.name}：${res.message}`
                              : `${m.name} 连接失败：${res.message}`,
                          );
                        }}
                      >
                        {t.common.test}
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
                          showToast(`已移除 MCP：${m.name}`);
                        }}
                      >
                        {t.common.remove}
                      </button>
                    </div>
                  </div>
                ))
              )}
            </>
          )}

          {skillsSection === "connectors" && (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.skills.navConnectors}</h2>
                  <p>按需扩展飞书文档、Notion、邮箱与日历等办公应用连接</p>
                </div>
              </div>
              <div className="empty-drawer">可通过 MCP 服务提前接入外部办公工具，原生连接器将在后续迭代提供。</div>
            </>
          )}
        </div>
      </div>
    </section>
  );
}
