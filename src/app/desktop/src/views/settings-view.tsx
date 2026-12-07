import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { resources } from "../shared/i18n/resources";
import {
  hostClient,
  type CustomAgentDefinition,
  type ModelProviderKind,
  type UserProfile,
} from "../shared/network/host-client";
import { useAppStore, type SettingsSection } from "../stores/app-store";

const PALETTE = ["#5a45c6", "#0d7c66", "#2563eb", "#c26d43", "#b83b5e", "#475569"];

const initialsOf = (name: string): string => {
  const trimmed = name.trim();
  if (!trimmed) return "P";
  return /^[a-zA-Z]/.test(trimmed) ? trimmed.slice(0, 2).toUpperCase() : trimmed.slice(0, 1);
};

export function SettingsView() {
  const queryClient = useQueryClient();
  const { locale, settingsSection, setSettingsSection, showToast } = useAppStore();
  const t = resources[locale];

  const profilesQuery = useQuery({ queryKey: ["profiles"], queryFn: hostClient.listProfiles });
  const agentsQuery = useQuery({ queryKey: ["agents"], queryFn: hostClient.listAgents });
  const providersQuery = useQuery({ queryKey: ["model-providers"], queryFn: hostClient.listModelProviders });

  const profiles = profilesQuery.data ?? [];
  const activeProfile = profiles.find((p) => p.isActive) ?? profiles[0] ?? null;

  const [profileOverride, setProfileOverride] = useState<UserProfile | null>(null);
  const profileDraft = profileOverride ?? activeProfile;

  const [editingAgent, setEditingAgent] = useState<Omit<CustomAgentDefinition, "updatedAt"> | null>(null);

  const [creatingProvider, setCreatingProvider] = useState(false);
  const [providerName, setProviderName] = useState("");
  const [providerKind, setProviderKind] = useState<ModelProviderKind>("OpenAIChatCompletion");
  const [providerBaseUrl, setProviderBaseUrl] = useState("");
  const [providerModel, setProviderModel] = useState("");
  const [providerApiKey, setProviderApiKey] = useState("");

  const navItems: Array<{ id: SettingsSection; label: string }> = [
    { id: "profile", label: t.settings.navProfile },
    { id: "agents", label: t.settings.navAgents },
    { id: "models", label: t.settings.navModels },
    { id: "safety", label: t.settings.navSafety },
  ];

  const handleSaveProfile = async () => {
    if (!profileDraft) return;
    try {
      await hostClient.saveProfile({ ...profileDraft, isActive: true });
      setProfileOverride(null);
      await queryClient.invalidateQueries({ queryKey: ["profiles"] });
      showToast("已保存个人资料");
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  const handleSaveCustomAgent = async () => {
    if (!editingAgent || !editingAgent.name.trim()) {
      showToast("请填写智能体名称");
      return;
    }
    try {
      await hostClient.saveCustomAgent(editingAgent);
      setEditingAgent(null);
      await queryClient.invalidateQueries({ queryKey: ["agents"] });
      showToast("已保存自定义智能体");
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  const handleSaveProvider = async () => {
    if (!providerName.trim() || !providerModel.trim()) {
      showToast("请填写名称和默认模型");
      return;
    }
    try {
      const saved = await hostClient.saveModelProvider({
        id: "",
        name: providerName.trim(),
        kind: providerKind,
        baseUrl: providerBaseUrl.trim() || null,
        defaultModel: providerModel.trim(),
        enabled: true,
      });

      if (providerApiKey.trim()) {
        if (window.peonyai?.saveSecret) {
          await window.peonyai.saveSecret(`model:${saved.id}`, providerApiKey.trim());
        }
        await hostClient.setModelSecret(saved.id, providerApiKey.trim());
      }

      setProviderName("");
      setProviderBaseUrl("");
      setProviderModel("");
      setProviderApiKey("");
      setCreatingProvider(false);
      await queryClient.invalidateQueries({ queryKey: ["model-providers"] });
      showToast(`已保存模型提供方：${saved.name}`);
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  const adapters = agentsQuery.data?.adapters ?? [];
  const customAgents = agentsQuery.data?.customAgents ?? [];
  const providers = providersQuery.data ?? [];

  return (
    <section className="settings-view">
      <aside className="settings-sidebar">
        <div className="sidebar-header">
          <span className="sidebar-title">{t.settings.title}</span>
        </div>
        <div className="settings-nav-list">
          {navItems.map((item) => (
            <button
              key={item.id}
              className={`settings-nav-item ${settingsSection === item.id ? "active" : ""}`}
              type="button"
              onClick={() => {
                setSettingsSection(item.id);
                setEditingAgent(null);
              }}
            >
              {item.label}
            </button>
          ))}
        </div>
      </aside>

      <div className="page-scroll">
        <div className="page-container">
          {settingsSection === "profile" && profileDraft && (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.settings.navProfile}</h2>
                  <p>无需登录账号，用户信息保存在本地，让智能体了解你的角色与表达偏好</p>
                </div>
              </div>

              <div className="studio-group">
                <div className="profile-header-left">
                  <span className="profile-avatar-lg">{initialsOf(profileDraft.name)}</span>
                  <div>
                    <h4 style={{ margin: "0 0 2px" }}>{profileDraft.name}</h4>
                    <p style={{ margin: 0, fontSize: 12.5, color: "var(--text-secondary)" }}>
                      {profileDraft.role}
                    </p>
                  </div>
                </div>
                <div className="form-grid">
                  <div className="form-field">
                    <label>怎么称呼你</label>
                    <input
                      className="form-input"
                      value={profileDraft.name}
                      onChange={(e) => setProfileOverride({ ...profileDraft, name: e.target.value })}
                    />
                  </div>
                  <div className="form-field">
                    <label>身份 / 岗位</label>
                    <input
                      className="form-input"
                      value={profileDraft.role}
                      onChange={(e) => setProfileOverride({ ...profileDraft, role: e.target.value })}
                    />
                  </div>
                </div>
                <div className="form-field">
                  <label>偏好的沟通风格</label>
                  <select
                    className="form-select"
                    value={profileDraft.tone}
                    onChange={(e) => setProfileOverride({ ...profileDraft, tone: e.target.value })}
                  >
                    <option value="concise">简洁直接（先给结论，再给要点）</option>
                    <option value="detailed">详尽细致（保留完整推理和背景）</option>
                    <option value="formal">商务正式（适合汇报和对外发送）</option>
                  </select>
                </div>
                <div className="form-field">
                  <label>希望智能体了解的背景</label>
                  <textarea
                    className="form-textarea"
                    value={profileDraft.bio}
                    onChange={(e) => setProfileOverride({ ...profileDraft, bio: e.target.value })}
                  />
                </div>
                <div className="profile-actions">
                  <span className="profile-hint">仅保存在本机，随时可修改</span>
                  <button className="btn-primary" type="button" onClick={() => void handleSaveProfile()}>
                    {t.common.save}
                  </button>
                </div>
              </div>
            </>
          )}

          {settingsSection === "agents" && (
            editingAgent ? (
              <>
                <div className="page-section-head">
                  <div>
                    <h2>{editingAgent.id ? `编辑智能体 · ${editingAgent.name}` : "设计新智能体"}</h2>
                    <p>定制名称、简介、模型与工作要求，右侧实时预览</p>
                  </div>
                  <div className="row-actions">
                    <button className="btn-secondary" type="button" onClick={() => setEditingAgent(null)}>
                      返回列表
                    </button>
                    <button className="btn-primary" type="button" onClick={() => void handleSaveCustomAgent()}>
                      {t.common.save}
                    </button>
                  </div>
                </div>

                <div className="agent-studio">
                  <div className="studio-form">
                    <div className="studio-group">
                      <h3 className="studio-group-title">基础身份</h3>
                      <div className="form-grid">
                        <div className="form-field">
                          <label>名称</label>
                          <input
                            className="form-input"
                            value={editingAgent.name}
                            placeholder="例如：周报与复盘助手"
                            onChange={(e) => setEditingAgent({ ...editingAgent, name: e.target.value })}
                          />
                        </div>
                        <div className="form-field">
                          <label>模型提供方</label>
                          <select
                            className="form-select"
                            value={editingAgent.modelProviderId ?? ""}
                            onChange={(e) =>
                              setEditingAgent({
                                ...editingAgent,
                                modelProviderId: e.target.value || null,
                              })
                            }
                          >
                            <option value="">使用默认启用提供方</option>
                            {providers.map((p) => (
                              <option key={p.id} value={p.id}>
                                {p.name} ({p.defaultModel})
                              </option>
                            ))}
                          </select>
                        </div>
                      </div>
                      <div className="form-field">
                        <label>一句话简介</label>
                        <input
                          className="form-input"
                          value={editingAgent.description}
                          onChange={(e) =>
                            setEditingAgent({ ...editingAgent, description: e.target.value })
                          }
                        />
                      </div>
                      <div className="form-field">
                        <label>标识配色</label>
                        <div className="color-swatches">
                          {PALETTE.map((hex) => (
                            <button
                              key={hex}
                              type="button"
                              className={`color-swatch ${editingAgent.accentColor === hex ? "selected" : ""}`}
                              style={{ background: hex }}
                              onClick={() => setEditingAgent({ ...editingAgent, accentColor: hex })}
                            />
                          ))}
                        </div>
                      </div>
                    </div>

                    <div className="studio-group">
                      <h3 className="studio-group-title">工作说明与风格</h3>
                      <textarea
                        className="form-textarea"
                        style={{ minHeight: 120 }}
                        value={editingAgent.instructions}
                        placeholder="描述该智能体的分析步骤、输出格式与表达风格……"
                        onChange={(e) =>
                          setEditingAgent({ ...editingAgent, instructions: e.target.value })
                        }
                      />
                    </div>
                  </div>

                  <aside className="studio-preview">
                    <span className="preview-label">实时预览</span>
                    <div className="preview-hero">
                      <span
                        className="agent-badge-avatar"
                        style={{ background: editingAgent.accentColor }}
                      >
                        {initialsOf(editingAgent.name || "智")}
                      </span>
                      <div>
                        <h4 style={{ margin: "0 0 2px" }}>
                          {editingAgent.name || "未命名智能体"}
                        </h4>
                        <span style={{ fontSize: 12, color: "var(--text-muted)" }}>
                          Peony 自定义智能体
                        </span>
                      </div>
                    </div>
                    <p className="agent-card-desc">
                      {editingAgent.description || "填写简介后，这里会展示该智能体的工作定位。"}
                    </p>
                    <div className="preview-bubble">
                      {editingAgent.instructions || "在这里写下工作说明，智能体每次执行任务时都会遵循你的习惯。"}
                    </div>
                  </aside>
                </div>
              </>
            ) : (
              <>
                <div className="page-section-head">
                  <div>
                    <h2>{t.settings.navAgents}</h2>
                    <p>管理你设计的专属智能体，以及内置 Peony 与本机外部智能体运行时</p>
                  </div>
                  <button
                    className="btn-primary"
                    type="button"
                    onClick={() =>
                      setEditingAgent({
                        id: "",
                        name: "",
                        description: "",
                        accentColor: PALETTE[0],
                        modelProviderId: null,
                        modelId: null,
                        instructions: "",
                        skillIds: [],
                      })
                    }
                  >
                    + 设计新智能体
                  </button>
                </div>

                {customAgents.length > 0 && (
                  <>
                    <div className="section-bar">
                      <h3>我设计的智能体</h3>
                    </div>
                    <div className="agent-card-grid">
                      {customAgents.map((a) => (
                        <article key={a.id} className="agent-card">
                          <div className="agent-card-top">
                            <div className="agent-card-identity">
                              <span className="agent-badge-avatar" style={{ background: a.accentColor }}>
                                {initialsOf(a.name)}
                              </span>
                              <div>
                                <h4>{a.name}</h4>
                                <span>{a.modelId ?? "默认模型"}</span>
                              </div>
                            </div>
                            <span className="badge badge-added">自定义</span>
                          </div>
                          <p className="agent-card-desc">{a.description}</p>
                          <div className="agent-card-footer">
                            <span />
                            <div className="row-actions">
                              <button
                                className="btn-secondary"
                                type="button"
                                onClick={() => setEditingAgent({ ...a })}
                              >
                                {t.common.edit}
                              </button>
                              <button
                                className="btn-ghost-danger"
                                type="button"
                                onClick={async () => {
                                  await hostClient.deleteCustomAgent(a.id);
                                  await queryClient.invalidateQueries({ queryKey: ["agents"] });
                                  showToast(`已删除智能体：${a.name}`);
                                }}
                              >
                                {t.common.delete}
                              </button>
                            </div>
                          </div>
                        </article>
                      ))}
                    </div>
                  </>
                )}

                <div className="section-bar">
                  <h3>内置与本机智能体</h3>
                </div>
                <div className="agent-card-grid">
                  {adapters.map((item) => (
                    <article key={item.descriptor.id} className="agent-card">
                      <div className="agent-card-top">
                        <div className="agent-card-identity">
                          <span
                            className="agent-badge-avatar"
                            style={{ background: item.descriptor.accentColor }}
                          >
                            {initialsOf(item.descriptor.displayName)}
                          </span>
                          <div>
                            <h4>{item.descriptor.displayName}</h4>
                            <span>{item.availability.version ?? (item.descriptor.id === "peony" ? "默认内置" : "外部接入")}</span>
                          </div>
                        </div>
                        <span
                          className={`badge ${item.availability.isAvailable ? "badge-added" : "badge-restored"}`}
                        >
                          {item.availability.isAvailable ? t.common.available : t.common.unavailable}
                        </span>
                      </div>
                      <p className="agent-card-desc">
                        {item.availability.isAvailable
                          ? item.descriptor.description
                          : item.availability.message}
                      </p>
                    </article>
                  ))}
                </div>
              </>
            )
          )}

          {settingsSection === "models" && (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.settings.navModels}</h2>
                  <p>支持 OpenAI Chat Completion、Claude Messages 与 OpenAI 兼容接口（Azure OpenAI / Ollama / DeepSeek 等），密钥仅加密保存在系统安全存储中</p>
                </div>
                {!creatingProvider && (
                  <button
                    className="btn-primary"
                    type="button"
                    onClick={() => setCreatingProvider(true)}
                  >
                    + 添加模型提供方
                  </button>
                )}
              </div>

              {creatingProvider && (
                <div className="studio-group">
                  <div className="section-bar">
                    <h3 className="studio-group-title">添加模型提供方</h3>
                    <button
                      className="btn-secondary"
                      type="button"
                      onClick={() => setCreatingProvider(false)}
                    >
                      {t.common.cancel}
                    </button>
                  </div>
                  <div className="form-grid">
                    <div className="form-field">
                      <label>名称</label>
                      <input
                        className="form-input"
                        value={providerName}
                        placeholder="例如：OpenAI / Anthropic / 本机 Ollama"
                        onChange={(e) => setProviderName(e.target.value)}
                      />
                    </div>
                    <div className="form-field">
                      <label>接口协议</label>
                      <select
                        className="form-select"
                        value={providerKind}
                        onChange={(e) => setProviderKind(e.target.value as ModelProviderKind)}
                      >
                        <option value="OpenAIChatCompletion">OpenAI Chat Completion</option>
                        <option value="ClaudeMessages">Claude Messages（Anthropic）</option>
                        <option value="OpenAICompatible">OpenAI Chat Completion 兼容接口</option>
                      </select>
                    </div>
                    <div className="form-field">
                      <label>默认模型名称</label>
                      <input
                        className="form-input"
                        value={providerModel}
                        placeholder="例如：gpt-4.1 / claude-sonnet-4-5 / qwen3"
                        onChange={(e) => setProviderModel(e.target.value)}
                      />
                    </div>
                    <div className="form-field">
                      <label>服务端点 Base URL（可选）</label>
                      <input
                        className="form-input"
                        value={providerBaseUrl}
                        placeholder="例如：http://127.0.0.1:11434/v1"
                        onChange={(e) => setProviderBaseUrl(e.target.value)}
                      />
                    </div>
                  </div>
                  <div className="form-field">
                    <label>API Key（经操作系统安全存储加密保存）</label>
                    <input
                      className="form-input"
                      type="password"
                      value={providerApiKey}
                      placeholder="输入密钥；本机 Ollama 可留空"
                      onChange={(e) => setProviderApiKey(e.target.value)}
                    />
                  </div>
                  <div className="profile-actions">
                    <span className="profile-hint">密钥不会写入 SQLite 或明文配置文件</span>
                    <button
                      className="btn-primary"
                      type="button"
                      onClick={() => void handleSaveProvider()}
                    >
                      {t.common.save}
                    </button>
                  </div>
                </div>
              )}

              {providers.length === 0 ? (
                <div className="empty-drawer">尚未配置模型提供方，点击右上角「+ 添加模型提供方」开始。</div>
              ) : (
                providers.map((p) => (
                  <div key={p.id} className="pref-row">
                    <div>
                      <h4>
                        {p.name} · {p.defaultModel}
                      </h4>
                      <p>
                        {String(p.kind)}
                        {p.baseUrl ? ` · ${p.baseUrl}` : ""}
                      </p>
                    </div>
                    <div className="row-actions">
                      <button
                        className="btn-secondary"
                        type="button"
                        onClick={async () => {
                          const res = await hostClient.testModelProvider(p.id);
                          showToast(res.success ? `连接成功：${res.message}` : `连接失败：${res.message}`);
                        }}
                      >
                        {t.common.test}
                      </button>
                      <button
                        className="btn-ghost-danger"
                        type="button"
                        onClick={async () => {
                          if (window.peonyai?.deleteSecret) {
                            await window.peonyai.deleteSecret(`model:${p.id}`);
                          }
                          await hostClient.deleteModelProvider(p.id);
                          await queryClient.invalidateQueries({ queryKey: ["model-providers"] });
                          showToast(`已移除：${p.name}`);
                        }}
                      >
                        {t.common.delete}
                      </button>
                    </div>
                  </div>
                ))
              )}
            </>
          )}

          {settingsSection === "safety" && (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.settings.navSafety}</h2>
                  <p>保护你的本机文件夹，确保每一次改动都可控、可撤销</p>
                </div>
              </div>
              <div className="pref-row">
                <div>
                  <h4>仅访问你选择的文件夹</h4>
                  <p>智能体默认只在当前任务绑定的文件夹内工作，越界访问会被拦截。</p>
                </div>
                <span className="badge badge-added">{t.common.enabled}</span>
              </div>
              <div className="pref-row">
                <div>
                  <h4>修改前自动备份原文件</h4>
                  <p>非 Git 目录也会在修改或删除前自动留存备份，随时可一键恢复原样。</p>
                </div>
                <span className="badge badge-added">{t.common.enabled}</span>
              </div>
            </>
          )}
        </div>
      </div>
    </section>
  );
}
