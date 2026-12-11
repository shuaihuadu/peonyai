import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { resources } from "../shared/i18n/resources";
import { hostClient } from "../shared/network/host-client";
import {
  formatDateTime,
  getSystemTimeZone,
  getTimeZoneOptions,
} from "../shared/time/format";
import { useAppStore, type SchedulesSection } from "../stores/app-store";

export function SchedulesView() {
  const queryClient = useQueryClient();
  const { locale, schedulesSection, setSchedulesSection, showToast } = useAppStore();
  const t = resources[locale];
  const systemTimeZone = getSystemTimeZone();
  const timeZoneOptions = getTimeZoneOptions(t.schedules.systemTimeZone);

  const [creating, setCreating] = useState(false);
  const [name, setName] = useState("");
  const [cadence, setCadence] = useState("每天 09:00");
  const [timeZoneId, setTimeZoneId] = useState(systemTimeZone);
  const [agentId, setAgentId] = useState("peony-agent");
  const [folderId, setFolderId] = useState("");
  const [prompt, setPrompt] = useState("");

  const schedulesQuery = useQuery({ queryKey: ["schedules"], queryFn: hostClient.listSchedules });
  const runsQuery = useQuery({ queryKey: ["schedule-runs"], queryFn: hostClient.listScheduleRuns });
  const foldersQuery = useQuery({ queryKey: ["folders"], queryFn: hostClient.listFolders });
  const agentsQuery = useQuery({ queryKey: ["agents"], queryFn: hostClient.listAgents });

  const schedules = schedulesQuery.data ?? [];
  const runs = runsQuery.data ?? [];
  const folders = foldersQuery.data ?? [];
  const availableAgents = [
    ...(agentsQuery.data?.adapters ?? [])
      .filter((a) => a.availability.isAvailable)
      .map((a) => ({ id: a.descriptor.id === "peony" ? "peony-agent" : a.descriptor.id, name: a.descriptor.displayName })),
    ...(agentsQuery.data?.userDefinedAgents ?? [])
      .filter((a) => !(agentsQuery.data?.adapters ?? []).some((adapter) => adapter.availability.isAvailable && (adapter.descriptor.id === "peony" ? "peony-agent" : adapter.descriptor.id) === a.id))
      .map((a) => ({ id: a.id, name: a.name })),
  ];

  const filtered =
    schedulesSection === "active"
      ? schedules.filter((s) => s.enabled)
      : schedulesSection === "paused"
        ? schedules.filter((s) => !s.enabled)
        : schedules;

  const navItems: Array<{ id: SchedulesSection; label: string }> = [
    { id: "all", label: t.schedules.navAll },
    { id: "active", label: t.schedules.navActive },
    { id: "paused", label: t.schedules.navPaused },
    { id: "history", label: t.schedules.navHistory },
  ];

  const handleAddScheduleFolder = async () => {
    try {
      const picked = window.peonyai?.selectDirectory
        ? await window.peonyai.selectDirectory()
        : window.prompt("请输入本地文件夹绝对路径")?.trim() || null;
      if (!picked) return;
      const added = await hostClient.addFolder(picked);
      await queryClient.invalidateQueries({ queryKey: ["folders"] });
      setFolderId(added.id);
      showToast(`已绑定并选中文件夹：${added.name}`);
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  const handleSave = async () => {
    const targetFolderId = folderId || folders[0]?.id;
    if (!name.trim() || !prompt.trim() || !targetFolderId) {
      showToast("请填写任务名称、执行内容并确保已绑定至少一个文件夹");
      return;
    }
    try {
      await hostClient.saveSchedule({
        id: "",
        name: name.trim(),
        cadence,
        agentId,
        folderId: targetFolderId,
        prompt: prompt.trim(),
        enabled: true,
        lastRunSummary: null,
        timeZoneId: timeZoneId || systemTimeZone,
      });
      setName("");
      setPrompt("");
      setCreating(false);
      await queryClient.invalidateQueries({ queryKey: ["schedules"] });
      showToast("已保存定时任务");
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  return (
    <section className="settings-view">
      <aside className="settings-sidebar">
        <div className="sidebar-header">
          <span className="sidebar-title">{t.schedules.title}</span>
        </div>
        <div className="settings-nav-list">
          {navItems.map((item) => (
            <button
              key={item.id}
              className={`settings-nav-item ${schedulesSection === item.id ? "active" : ""}`}
              type="button"
              onClick={() => {
                setSchedulesSection(item.id);
                setCreating(false);
              }}
            >
              {item.label}
            </button>
          ))}
        </div>
      </aside>

      <div className="page-scroll">
        <div className="page-container">
          {schedulesSection === "history" ? (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{t.schedules.navHistory}</h2>
                  <p>查看最近定时任务的触发时间与执行结果摘要</p>
                </div>
              </div>
              {runs.length === 0 ? (
                <div className="empty-drawer">暂无执行记录</div>
              ) : (
                runs.map((run) => (
                  <div key={run.id} className="pref-row">
                    <div>
                      <h4>{run.scheduleId}</h4>
                      <p>
                        {formatDateTime(run.executedAt, locale)} · {run.summary}
                      </p>
                    </div>
                    <span className="badge badge-added">{run.status}</span>
                  </div>
                ))
              )}
            </>
          ) : (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{navItems.find((i) => i.id === schedulesSection)?.label}</h2>
                  <p>按日、工作日、周或月自动执行重复工作并保留执行记录</p>
                </div>
                {!creating && (
                  <button className="btn-primary" type="button" onClick={() => setCreating(true)}>
                    {t.schedules.addSchedule}
                  </button>
                )}
              </div>

              {creating && (
                <div className="studio-group">
                  <div className="section-bar">
                    <h3 className="studio-group-title">新建定时任务</h3>
                    <button className="btn-secondary" type="button" onClick={() => setCreating(false)}>
                      {t.common.cancel}
                    </button>
                  </div>
                  <div className="form-grid">
                    <div className="form-field">
                      <label>任务名称</label>
                      <input
                        className="form-input"
                        value={name}
                        placeholder="例如：每周五整理团队周报"
                        onChange={(e) => setName(e.target.value)}
                      />
                    </div>
                    <div className="form-field">
                      <label>执行频率</label>
                      <select
                        className="form-select"
                        value={cadence}
                        onChange={(e) => setCadence(e.target.value)}
                      >
                        <option value="每天 09:00">每天 09:00</option>
                        <option value="每个工作日 09:30">每个工作日 09:30</option>
                        <option value="每周五 17:30">每周五 17:30</option>
                        <option value="每月 1 日 10:00">每月 1 日 10:00</option>
                      </select>
                    </div>
                    <div className="form-field">
                      <label>{t.schedules.timeZoneLabel}</label>
                      <select
                        className="form-select"
                        value={timeZoneId}
                        onChange={(e) => setTimeZoneId(e.target.value)}
                      >
                        {timeZoneOptions.map((tz) => (
                          <option key={tz.id} value={tz.id}>
                            {tz.label}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div className="form-field">
                      <label>使用的智能体</label>
                      <select
                        className="form-select"
                        value={agentId}
                        onChange={(e) => setAgentId(e.target.value)}
                      >
                        {availableAgents.map((a) => (
                          <option key={a.id} value={a.id}>
                            {a.name}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div className="form-field">
                      <label>目标文件夹</label>
                      <div className="path-add-bar">
                        <select
                          className="form-select"
                          value={folderId || folders[0]?.id || ""}
                          onChange={(e) => setFolderId(e.target.value)}
                        >
                          {folders.length === 0 && <option value="">尚未绑定文件夹</option>}
                          {folders.map((f) => (
                            <option key={f.id} value={f.id}>
                              {f.name}
                            </option>
                          ))}
                        </select>
                        <button
                          className="btn-secondary"
                          type="button"
                          onClick={() => void handleAddScheduleFolder()}
                        >
                          选择目录
                        </button>
                      </div>
                    </div>
                  </div>
                  <div className="form-field">
                    <label>到点自动执行的内容</label>
                    <textarea
                      className="form-textarea"
                      value={prompt}
                      placeholder="描述定时触发时要智能体完成的工作……"
                      onChange={(e) => setPrompt(e.target.value)}
                    />
                  </div>
                  <div className="profile-actions">
                    <span className="profile-hint">定时计划将保存在本地 SQLite</span>
                    <button className="btn-primary" type="button" onClick={() => void handleSave()}>
                      {t.common.save}
                    </button>
                  </div>
                </div>
              )}

              {filtered.length === 0 ? (
                <div className="empty-drawer">当前分类下还没有定时任务</div>
              ) : (
                filtered.map((sch) => {
                  const folder = folders.find((f) => f.id === sch.folderId);
                  return (
                    <article key={sch.id} className="schedule-card">
                      <div className="schedule-top">
                        <div className="schedule-title-row">
                          <h4>{sch.name}</h4>
                          <span className={`badge ${sch.enabled ? "badge-added" : "badge-restored"}`}>
                            {sch.cadence}
                          </span>
                          <span className="mini-pill">{sch.timeZoneId || systemTimeZone}</span>
                          <span className="mini-pill">{sch.agentId}</span>
                          {folder && <span className="mini-pill">{folder.name}</span>}
                        </div>
                        <div className="row-actions">
                          <button
                            className="btn-secondary"
                            type="button"
                            onClick={async () => {
                              try {
                                const run = await hostClient.runScheduleNow(sch.id);
                                await queryClient.invalidateQueries({ queryKey: ["schedules"] });
                                await queryClient.invalidateQueries({ queryKey: ["schedule-runs"] });
                                showToast(`${sch.name}：${run.status}`);
                              } catch (err) {
                                showToast(err instanceof Error ? err.message : String(err));
                              }
                            }}
                          >
                            {t.schedules.runNow}
                          </button>
                          <button
                            className="btn-secondary"
                            type="button"
                            onClick={async () => {
                              await hostClient.saveSchedule({ ...sch, enabled: !sch.enabled });
                              await queryClient.invalidateQueries({ queryKey: ["schedules"] });
                            }}
                          >
                            {sch.enabled ? t.common.enabled : t.schedules.paused}
                          </button>
                          <button
                            className="btn-ghost-danger"
                            type="button"
                            onClick={async () => {
                              await hostClient.deleteSchedule(sch.id);
                              await queryClient.invalidateQueries({ queryKey: ["schedules"] });
                              showToast(`已删除：${sch.name}`);
                            }}
                          >
                            {t.common.delete}
                          </button>
                        </div>
                      </div>
                      <p className="schedule-prompt">{sch.prompt}</p>
                      <div className="schedule-meta">
                        <span>上次运行：{sch.lastRunSummary ?? "尚未运行"}</span>
                        <span>{sch.enabled ? "已开启" : t.schedules.paused}</span>
                      </div>
                    </article>
                  );
                })
              )}
            </>
          )}
        </div>
      </div>
    </section>
  );
}
