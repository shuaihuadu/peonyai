import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { resources } from "../shared/i18n/resources";
import { viewCopy } from "../shared/i18n/view-copy";
import { hostClient, type ScheduleDefinition } from "../shared/network/host-client";
import {
  formatDateTime,
  getSystemTimeZone,
  getTimeZoneOptions,
} from "../shared/time/format";
import { useAppStore, type SchedulesSection } from "../stores/app-store";

const cadenceValues = ["每天 09:00", "每个工作日 09:30", "每周五 17:30", "每月 1 日 10:00"];

export function SchedulesView() {
  const queryClient = useQueryClient();
  const { locale, schedulesSection, setSchedulesSection, showToast } = useAppStore();
  const t = resources[locale];
  const copy = viewCopy[locale];
  const cadenceLabel = (value: string) => copy.schedules.cadenceLabels[cadenceValues.indexOf(value)] ?? value;
  const statusLabel = (status: string) => Object.hasOwn(copy.schedules.status, status)
    ? copy.schedules.status[status as keyof typeof copy.schedules.status]
    : status;
  const systemTimeZone = getSystemTimeZone();
  const timeZoneOptions = getTimeZoneOptions(t.schedules.systemTimeZone);

  const [form, setForm] = useState<ScheduleDefinition | "new" | null>(null);
  const [name, setName] = useState("");
  const [cadence, setCadence] = useState(cadenceValues[0]);
  const [timeZoneId, setTimeZoneId] = useState(systemTimeZone);
  const [agentId, setAgentId] = useState("peony-agent");
  const [folderId, setFolderId] = useState("");
  const [prompt, setPrompt] = useState("");
  const [saving, setSaving] = useState(false);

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

  const openForm = (schedule?: ScheduleDefinition) => {
    setName(schedule?.name ?? "");
    setCadence(schedule?.cadence ?? cadenceValues[0]);
    setTimeZoneId(schedule?.timeZoneId || systemTimeZone);
    setAgentId(schedule?.agentId ?? "peony-agent");
    setFolderId(schedule?.folderId ?? "");
    setPrompt(schedule?.prompt ?? "");
    setForm(schedule ?? "new");
  };

  const handleAddScheduleFolder = async () => {
    try {
      const picked = window.peonyai?.selectDirectory
        ? await window.peonyai.selectDirectory()
        : window.prompt(copy.common.folderPath)?.trim() || null;
      if (!picked) return;
      const added = await hostClient.addFolder(picked);
      await queryClient.invalidateQueries({ queryKey: ["folders"] });
      setFolderId(added.id);
      showToast(copy.schedules.folderAdded(added.name));
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  const handleSave = async () => {
    if (!form || saving) return;
    const targetFolderId = folderId || folders[0]?.id;
    if (!name.trim() || !prompt.trim() || !targetFolderId) {
      showToast(copy.schedules.required);
      return;
    }
    const original = form === "new" ? null : schedules.find((schedule) => schedule.id === form.id) ?? form;
    setSaving(true);
    try {
      await hostClient.saveSchedule({
        id: original?.id ?? "",
        name: name.trim(),
        cadence,
        agentId,
        folderId: targetFolderId,
        prompt: prompt.trim(),
        enabled: original?.enabled ?? true,
        lastRunSummary: original?.lastRunSummary ?? null,
        timeZoneId: timeZoneId || systemTimeZone,
      });
      setForm(null);
      await queryClient.invalidateQueries({ queryKey: ["schedules"] });
      showToast(copy.schedules.saved);
    } catch (err) {
      showToast(err instanceof Error ? err.message : String(err));
    } finally {
      setSaving(false);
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
                setForm(null);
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
                  <p>{copy.schedules.historyDescription}</p>
                </div>
              </div>
              {runs.length === 0 ? (
                <div className="empty-drawer">{copy.schedules.emptyHistory}</div>
              ) : (
                runs.map((run) => (
                  <div key={run.id} className="pref-row">
                    <div>
                      <h4>{run.scheduleId}</h4>
                      <p>
                        {formatDateTime(run.executedAt, locale)} · {run.summary}
                      </p>
                    </div>
                    <span className="badge badge-added">{statusLabel(run.status)}</span>
                  </div>
                ))
              )}
            </>
          ) : (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{navItems.find((i) => i.id === schedulesSection)?.label}</h2>
                  <p>{copy.schedules.description}</p>
                </div>
                {!form && (
                  <button className="btn-primary" type="button" disabled={saving} onClick={() => openForm()}>
                    {t.schedules.addSchedule}
                  </button>
                )}
              </div>

              {form && (
                <div className="studio-group">
                  <div className="section-bar">
                    <h3 className="studio-group-title">{form === "new" ? t.schedules.createTitle : t.schedules.editTitle}</h3>
                    <button className="btn-secondary" type="button" disabled={saving} onClick={() => setForm(null)}>
                      {t.common.cancel}
                    </button>
                  </div>
                  <div className="form-grid">
                    <div className="form-field">
                      <label htmlFor="schedule-name">{copy.schedules.name}</label>
                      <input
                        id="schedule-name"
                        className="form-input"
                        value={name}
                        placeholder={copy.schedules.namePlaceholder}
                        onChange={(e) => setName(e.target.value)}
                      />
                    </div>
                    <div className="form-field">
                      <label htmlFor="schedule-cadence">{copy.schedules.cadence}</label>
                      <select
                        id="schedule-cadence"
                        className="form-select"
                        value={cadence}
                        onChange={(e) => setCadence(e.target.value)}
                      >
                        {!cadenceValues.includes(cadence) && <option value={cadence}>{cadence}</option>}
                        {cadenceValues.map((value) => <option key={value} value={value}>{cadenceLabel(value)}</option>)}
                      </select>
                    </div>
                    <div className="form-field">
                      <label htmlFor="schedule-time-zone">{t.schedules.timeZoneLabel}</label>
                      <select
                        id="schedule-time-zone"
                        className="form-select"
                        value={timeZoneId}
                        onChange={(e) => setTimeZoneId(e.target.value)}
                      >
                        {!timeZoneOptions.some((zone) => zone.id === timeZoneId) && <option value={timeZoneId}>{timeZoneId}</option>}
                        {timeZoneOptions.map((tz) => (
                          <option key={tz.id} value={tz.id}>
                            {tz.label}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div className="form-field">
                      <label htmlFor="schedule-agent">{copy.schedules.agent}</label>
                      <select
                        id="schedule-agent"
                        className="form-select"
                        value={agentId}
                        onChange={(e) => setAgentId(e.target.value)}
                      >
                        {!availableAgents.some((agent) => agent.id === agentId) && <option value={agentId}>{agentId}</option>}
                        {availableAgents.map((a) => (
                          <option key={a.id} value={a.id}>
                            {a.name}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div className="form-field">
                      <label htmlFor="schedule-folder">{copy.schedules.folder}</label>
                      <div className="path-add-bar">
                        <select
                          id="schedule-folder"
                          className="form-select"
                          value={folderId || folders[0]?.id || ""}
                          onChange={(e) => setFolderId(e.target.value)}
                        >
                          {folderId && !folders.some((folder) => folder.id === folderId) && <option value={folderId}>{folderId}</option>}
                          {!folderId && folders.length === 0 && <option value="">{copy.schedules.noFolder}</option>}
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
                          {copy.common.chooseDirectory}
                        </button>
                      </div>
                    </div>
                  </div>
                  <div className="form-field">
                    <label htmlFor="schedule-prompt">{copy.schedules.prompt}</label>
                    <textarea
                      id="schedule-prompt"
                      className="form-textarea"
                      value={prompt}
                      placeholder={copy.schedules.promptPlaceholder}
                      onChange={(e) => setPrompt(e.target.value)}
                    />
                  </div>
                  <div className="profile-actions">
                    <button className="btn-primary" type="button" disabled={saving} onClick={() => void handleSave()}>
                      {t.common.save}
                    </button>
                  </div>
                </div>
              )}

              {filtered.length === 0 ? (
                <div className="empty-drawer">{copy.schedules.empty}</div>
              ) : (
                filtered.map((sch) => {
                  const folder = folders.find((f) => f.id === sch.folderId);
                  return (
                    <article key={sch.id} className="schedule-card">
                      <div className="schedule-top">
                        <div className="schedule-title-row">
                          <h4>{sch.name}</h4>
                          <span className={`badge ${sch.enabled ? "badge-added" : "badge-restored"}`}>
                            {cadenceLabel(sch.cadence)}
                          </span>
                          <span className="mini-pill">{sch.timeZoneId || systemTimeZone}</span>
                          <span className="mini-pill">{sch.agentId}</span>
                          {folder && <span className="mini-pill">{folder.name}</span>}
                        </div>
                        <div className="row-actions">
                          <button className="btn-secondary" type="button" disabled={saving} onClick={() => openForm(sch)}>
                            {t.schedules.editSchedule}
                          </button>
                          <button
                            className="btn-secondary"
                            type="button"
                            onClick={async () => {
                              try {
                                const run = await hostClient.runScheduleNow(sch.id);
                                await queryClient.invalidateQueries({ queryKey: ["schedules"] });
                                await queryClient.invalidateQueries({ queryKey: ["schedule-runs"] });
                                showToast(`${sch.name}: ${statusLabel(run.status)}`);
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
                              showToast(copy.schedules.deleted(sch.name));
                            }}
                          >
                            {t.common.delete}
                          </button>
                        </div>
                      </div>
                      <p className="schedule-prompt">{sch.prompt}</p>
                      <div className="schedule-meta">
                        <span>{copy.schedules.lastRun(sch.lastRunSummary ?? copy.schedules.neverRun)}</span>
                        <span>{sch.enabled ? t.common.enabled : t.schedules.paused}</span>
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
