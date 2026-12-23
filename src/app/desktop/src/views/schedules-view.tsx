import { useState, type FocusEvent } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Temporal } from "@js-temporal/polyfill";
import { Loading } from "../components/ui/loading";
import { resources } from "../shared/i18n/resources";
import { viewCopy } from "../shared/i18n/view-copy";
import { hostClient, HostRequestError, type ScheduleDefinition, type ScheduleTrigger, type ScheduleWeekday } from "../shared/network/host-client";
import {
  formatDateTime,
  getSystemTimeZone,
  getTimeZoneOptions,
} from "../shared/time/format";
import { useAppStore, type SchedulesSection } from "../stores/app-store";

const triggerKinds = ["Once", "Daily", "Weekly", "Monthly", "Interval"] as const;
const weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"] as const;
const monthDays = Array.from({ length: 31 }, (_, index) => index + 1);
const maxIntervalMinutes = 2_147_483_647;
const minutesPerIntervalUnit = { minutes: 1, hours: 60, days: 24 * 60 };
type IntervalUnit = keyof typeof minutesPerIntervalUnit;
type TriggerDraft = {
  kind: ScheduleTrigger["kind"];
  time: string;
  date: string;
  weekdays: ScheduleWeekday[];
  dayOfMonth: number;
  intervalAmount: string;
  intervalUnit: IntervalUnit;
};
const emptyTrigger: TriggerDraft = { kind: "Daily", time: "", date: "", weekdays: [], dayOfMonth: 1, intervalAmount: "", intervalUnit: "minutes" };

function showPickerOnFocus({ currentTarget }: FocusEvent<HTMLInputElement>) {
  if (navigator.userActivation?.isActive) {
    currentTarget.showPicker?.();
  }
}

function getIntervalUnit(minutes: number): IntervalUnit {
  if (minutes % minutesPerIntervalUnit.days === 0) return "days";
  return minutes % minutesPerIntervalUnit.hours === 0 ? "hours" : "minutes";
}

function toTriggerDraft(trigger: ScheduleTrigger, zone: string): TriggerDraft {
  if (trigger.kind === "Interval") {
    const start = Temporal.Instant.from(trigger.startAt).toZonedDateTimeISO(zone);
    const intervalUnit = getIntervalUnit(trigger.intervalMinutes);
    return {
      ...emptyTrigger, kind: trigger.kind,
      date: start.toPlainDate().toString(), time: start.toPlainTime().toString({ smallestUnit: "minute" }),
      intervalAmount: String(trigger.intervalMinutes / minutesPerIntervalUnit[intervalUnit]),
      intervalUnit,
    };
  }
  return {
    ...emptyTrigger, kind: trigger.kind, time: trigger.time.slice(0, 5),
    date: trigger.kind === "Once" ? trigger.date : "",
    weekdays: trigger.kind === "Weekly" ? trigger.weekdays : [],
    dayOfMonth: trigger.kind === "Monthly" ? trigger.dayOfMonth : 1,
  };
}

export function SchedulesView() {
  const queryClient = useQueryClient();
  const { locale, schedulesSection, setSchedulesSection, setActiveView, setSelectedTaskId, showToast } = useAppStore();
  const t = resources[locale];
  const copy = viewCopy[locale];
  const triggerCopy = t.schedules.trigger;
  const triggerLabel = ({ trigger, timeZoneId }: ScheduleDefinition) => {
    if (trigger.kind === "Interval") {
      const minutes = trigger.intervalMinutes;
      const unit = getIntervalUnit(minutes);
      const formatInterval = { minutes: triggerCopy.everyMinutes, hours: triggerCopy.everyHours, days: triggerCopy.everyDays }[unit];
      const interval = formatInterval(minutes / minutesPerIntervalUnit[unit]);
      return `${interval} · ${formatDateTime(trigger.startAt, locale, timeZoneId)}`;
    }
    const day = trigger.kind === "Once" ? trigger.date
      : trigger.kind === "Weekly" ? weekdays.filter((value) => trigger.weekdays.includes(value)).map((value) => triggerCopy.weekdays[value]).join(", ")
      : trigger.kind === "Monthly" ? triggerCopy.monthDay(trigger.dayOfMonth) : "";
    return [triggerCopy.types[trigger.kind], day, trigger.time.slice(0, 5)].filter(Boolean).join(" · ");
  };
  const statusLabel = (status: string) => status === "cancelled" ? t.schedules.runCancelled
    : Object.hasOwn(copy.schedules.status, status) ? copy.schedules.status[status as keyof typeof copy.schedules.status] : status;
  const systemTimeZone = getSystemTimeZone();
  const timeZoneOptions = getTimeZoneOptions(t.schedules.systemTimeZone);

  const [form, setForm] = useState<ScheduleDefinition | "new" | null>(null);
  const [name, setName] = useState("");
  const [draft, setDraft] = useState(emptyTrigger);
  const [timeZoneId, setTimeZoneId] = useState(systemTimeZone);
  const [agentId, setAgentId] = useState("peony-agent");
  const [folderId, setFolderId] = useState("");
  const [prompt, setPrompt] = useState("");
  const [saving, setSaving] = useState(false);

  const schedulesQuery = useQuery({ queryKey: ["schedules"], queryFn: hostClient.listSchedules });
  const historyQuery = useQuery({
    queryKey: ["schedule-runs"], queryFn: hostClient.listScheduleRuns,
    enabled: schedulesSection === "history", refetchInterval: 2000,
  });
  const activeRunsQuery = useQuery({
    queryKey: ["schedule-runs", "active"], queryFn: hostClient.listActiveScheduleRuns,
    enabled: schedulesSection === "active", refetchInterval: 2000,
  });
  const foldersQuery = useQuery({ queryKey: ["folders"], queryFn: hostClient.listFolders });
  const agentsQuery = useQuery({ queryKey: ["agents"], queryFn: hostClient.listAgents });

  const schedules = schedulesQuery.data ?? [];
  const showActiveRuns = schedulesSection === "active";
  const runsQuery = showActiveRuns ? activeRunsQuery : historyQuery;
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

  const filtered = schedulesSection === "paused" ? schedules.filter((s) => !s.enabled) : schedules;

  const openRunTask = async (taskId: string) => {
    try {
      await queryClient.fetchQuery({ queryKey: ["tasks", "detail", taskId], queryFn: () => hostClient.getTask(taskId), retry: false });
      setSelectedTaskId(taskId);
      setActiveView("home");
    } catch (error) {
      showToast(error instanceof HostRequestError && error.status === 404
        ? t.schedules.missingRunTask
        : error instanceof Error ? error.message : String(error));
    }
  };

  const navItems: Array<{ id: SchedulesSection; label: string }> = [
    { id: "all", label: t.schedules.navAll },
    { id: "active", label: t.schedules.navActive },
    { id: "paused", label: t.schedules.navPaused },
    { id: "history", label: t.schedules.navHistory },
  ];

  const openForm = (schedule?: ScheduleDefinition) => {
    const zone = schedule?.timeZoneId || systemTimeZone;
    setName(schedule?.name ?? "");
    setDraft(schedule ? toTriggerDraft(schedule.trigger, zone) : emptyTrigger);
    setTimeZoneId(zone);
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
    if (!draft.time) {
      showToast(triggerCopy.timeRequired);
      return;
    }
    if ((draft.kind === "Once" || draft.kind === "Interval") && !draft.date) {
      showToast(triggerCopy.dateRequired);
      return;
    }
    if (draft.kind === "Weekly" && draft.weekdays.length === 0) {
      showToast(triggerCopy.weekdaysRequired);
      return;
    }
    const original = form === "new" ? null : schedules.find((schedule) => schedule.id === form.id) ?? form;
    const zone = timeZoneId || systemTimeZone;
    const time = `${draft.time}:00`;
    let trigger: ScheduleTrigger;
    switch (draft.kind) {
      case "Once": trigger = { kind: draft.kind, date: draft.date, time }; break;
      case "Weekly": trigger = { kind: draft.kind, weekdays: draft.weekdays, time }; break;
      case "Monthly": trigger = { kind: draft.kind, dayOfMonth: draft.dayOfMonth, time }; break;
      case "Daily": trigger = { kind: draft.kind, time }; break;
      case "Interval": {
        const amount = Number(draft.intervalAmount);
        const intervalMinutes = amount * minutesPerIntervalUnit[draft.intervalUnit];
        if (!Number.isInteger(amount) || amount < 1 || intervalMinutes > maxIntervalMinutes) {
          showToast(triggerCopy.intervalRequired);
          return;
        }
        try {
          const wallTime = Temporal.PlainDateTime.from(`${draft.date}T${time}`);
          const start = wallTime.toZonedDateTime(zone, { disambiguation: "earlier" });
          if (!start.toPlainDateTime().equals(wallTime)) {
            showToast(triggerCopy.invalidStart);
            return;
          }
          trigger = { kind: draft.kind, startAt: start.toInstant().toString(), intervalMinutes };
        } catch {
          showToast(triggerCopy.invalidStart);
          return;
        }
        break;
      }
    }
    setSaving(true);
    try {
      await hostClient.saveSchedule({
        id: original?.id ?? "",
        name: name.trim(),
        trigger,
        agentId,
        folderId: targetFolderId,
        prompt: prompt.trim(),
        enabled: original?.enabled ?? true,
        lastRunSummary: original?.lastRunSummary ?? null,
        timeZoneId: zone,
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
          {showActiveRuns || schedulesSection === "history" ? (
            <>
              <div className="page-section-head">
                <div>
                  <h2>{showActiveRuns ? t.schedules.navActive : t.schedules.navHistory}</h2>
                  {!showActiveRuns && <p>{copy.schedules.historyDescription}</p>}
                </div>
              </div>
              {runsQuery.isPending ? (
                <Loading label={t.schedules.runListLoading} />
              ) : runsQuery.isError && runs.length === 0 ? (
                <div className="empty-drawer" role="alert">{t.schedules.runListFailed}</div>
              ) : runs.length === 0 ? (
                <div className="empty-drawer">{showActiveRuns ? t.schedules.emptyActiveRuns : copy.schedules.emptyHistory}</div>
              ) : (
                runs.map((run) => {
                  const schedule = schedules.find((item) => item.id === run.scheduleId);
                  const taskId = run.taskId;
                  return (
                    <div key={run.id} className="pref-row">
                      <div>
                        <h4>{schedule?.name ?? run.scheduleId}</h4>
                        <p>{formatDateTime(run.executedAt, locale, schedule?.timeZoneId)}{run.summary && ` · ${run.summary}`}</p>
                      </div>
                      <div className="row-actions">
                        <span className={`badge ${run.status === "failed" || run.status === "cancelled" ? "badge-restored" : "badge-added"}`}>{statusLabel(run.status)}</span>
                        {taskId && (
                          <button className="btn-secondary" type="button" onClick={() => void openRunTask(taskId)}>
                            {t.schedules.openRunTask}
                          </button>
                        )}
                      </div>
                    </div>
                  );
                })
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
                  <div className="form-grid schedule-form">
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
                    <div className="form-field schedule-field-wide">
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
                    <div className="form-field schedule-field-wide">
                      <label htmlFor="schedule-prompt">{copy.schedules.prompt}</label>
                      <textarea
                        id="schedule-prompt"
                        className="form-textarea"
                        value={prompt}
                        placeholder={copy.schedules.promptPlaceholder}
                        onChange={(e) => setPrompt(e.target.value)}
                      />
                    </div>
                    <div className="form-field">
                      <label htmlFor="schedule-trigger">{triggerCopy.repeatLabel}</label>
                      <select
                        id="schedule-trigger"
                        className="form-select"
                        value={draft.kind}
                        onChange={(e) => setDraft({ ...draft, kind: e.target.value as ScheduleTrigger["kind"] })}
                      >
                        {triggerKinds.map((kind) => <option key={kind} value={kind}>{triggerCopy.types[kind]}</option>)}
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
                    {draft.kind === "Weekly" && (
                      <fieldset className="schedule-weekdays">
                        <legend>{triggerCopy.weekdaysLabel}</legend>
                        <div className="schedule-weekday-options">
                          {weekdays.map((day) => (
                            <label key={day}>
                              <input
                                type="checkbox"
                                checked={draft.weekdays.includes(day)}
                                onChange={(e) => setDraft({ ...draft, weekdays: e.target.checked ? [...draft.weekdays, day] : draft.weekdays.filter((value) => value !== day) })}
                              />
                              {triggerCopy.weekdays[day]}
                            </label>
                          ))}
                        </div>
                      </fieldset>
                    )}
                    {draft.kind === "Monthly" && (
                      <div className="form-field">
                        <label htmlFor="schedule-day">{triggerCopy.monthDayLabel}</label>
                        <select
                          id="schedule-day"
                          className="form-select"
                          value={draft.dayOfMonth}
                          onChange={(e) => setDraft({ ...draft, dayOfMonth: Number(e.target.value) })}
                        >
                          {monthDays.map((day) => (
                            <option key={day} value={day}>{triggerCopy.monthDay(day)}</option>
                          ))}
                        </select>
                      </div>
                    )}
                    {(draft.kind === "Once" || draft.kind === "Interval") && (
                      <div className="form-field">
                        <label htmlFor="schedule-date">{draft.kind === "Interval" ? triggerCopy.startDateLabel : triggerCopy.dateLabel}</label>
                        <input id="schedule-date" className="form-input" type="date" required value={draft.date}
                          onFocus={showPickerOnFocus} onChange={(e) => setDraft({ ...draft, date: e.target.value })} />
                      </div>
                    )}
                    <div className="form-field">
                      <label htmlFor="schedule-time">{draft.kind === "Interval" ? triggerCopy.startTimeLabel : triggerCopy.timeLabel}</label>
                      <input
                        id="schedule-time"
                        className="form-input"
                        type="time"
                        required
                        value={draft.time}
                        onFocus={showPickerOnFocus}
                        onChange={(e) => setDraft({ ...draft, time: e.target.value })}
                      />
                    </div>
                    {draft.kind === "Interval" && (
                      <>
                        <div className="form-field">
                          <label htmlFor="schedule-interval">{triggerCopy.intervalLabel}</label>
                          <input id="schedule-interval" className="form-input" type="number" min={1} step={1} required
                            max={Math.floor(maxIntervalMinutes / minutesPerIntervalUnit[draft.intervalUnit])}
                            value={draft.intervalAmount} onChange={(e) => setDraft({ ...draft, intervalAmount: e.target.value })} />
                        </div>
                        <div className="form-field">
                          <label htmlFor="schedule-interval-unit">{triggerCopy.unitLabel}</label>
                          <select id="schedule-interval-unit" className="form-select" value={draft.intervalUnit}
                            onChange={(e) => setDraft({ ...draft, intervalUnit: e.target.value as IntervalUnit })}>
                            <option value="minutes">{triggerCopy.minutes}</option>
                            <option value="hours">{triggerCopy.hours}</option>
                            <option value="days">{triggerCopy.days}</option>
                          </select>
                        </div>
                      </>
                    )}
                  </div>
                  <div className="profile-actions">
                    <button className="btn-primary ms-auto" type="button" disabled={saving} onClick={() => void handleSave()}>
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
                            {triggerLabel(sch)}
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
