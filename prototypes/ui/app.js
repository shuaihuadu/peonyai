(() => {
  const data = window.PEONY_PROTOTYPE_DATA;

  const state = {
    lang: "zh-CN",
    theme: "light",
    activeView: "home", // home | skills | schedules | settings
    taskSidebarCollapsed: false,
    drawerOpen: false,
    drawerTab: "artifacts",
    selectedArtifactId: null,
    selectedProfileId: data.profiles[0].id,
    selectedTaskId: data.tasks[0].id,
    isDraftMode: false,
    draftFolderId: data.folders[0].id,
    draftAgentId: "peony",
    draftMode: "ask",
    attachedFiles: [],
    openPopover: null,
    skillsSection: "skills",
    schedulesSection: "all",
    settingsSection: "profile",
    editingAgentId: null,
    creatingSchedule: false,
    creatingMcp: false,
    models: [
      { name: "GPT-5.4", provider: "OpenAI", connected: true },
      { name: "Claude Sonnet 4.5", provider: "Anthropic", connected: true },
      { name: "本机模型 (Ollama)", provider: "离线运行", connected: true },
    ],
    skills: [
      { id: "doc", name: "Word 与长文档排版", desc: "自动生成结构清晰的报告、方案与纪要", enabled: true },
      { id: "sheet", name: "表格清洗与统计", desc: "支持多份 CSV / Excel 汇总、去重与图表分析", enabled: true },
      { id: "pdf", name: "PDF 资料整理", desc: "从 PDF 抽取表格、摘录要点并生成摘要", enabled: true },
      { id: "web", name: "联网资料调研", desc: "检索公开信息并整理附带来源的对比结论", enabled: true },
    ],
  };

  const $ = (id) => document.getElementById(id);
  const dict = () => data.i18n[state.lang];
  const getProfile = () => data.profiles.find((p) => p.id === state.selectedProfileId) ?? data.profiles[0];
  const getInitials = (name) => {
    const trimmed = String(name || "U").trim();
    return /^[a-zA-Z]/.test(trimmed) ? trimmed.slice(0, 2).toUpperCase() : trimmed.slice(0, 1);
  };
  const getTask = () => {
    if (state.isDraftMode) return null;
    return data.tasks.find((t) => t.id === state.selectedTaskId) ?? data.tasks[0] ?? null;
  };
  const getFolderById = (id) => data.folders.find((f) => f.id === id) ?? data.folders[0];
  const getActiveFolder = () => getFolderById(getTask() ? getTask().folderId : state.draftFolderId);
  const getActiveAgentId = () => (getTask() ? getTask().agentId : state.draftAgentId);
  const getActiveMode = () => (getTask() ? getTask().mode : state.draftMode);

  let toastTimer = null;
  const showToast = (msg) => {
    const el = $("toast");
    el.textContent = msg;
    el.classList.remove("hidden");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.add("hidden"), 2400);
  };

  const escapeHtml = (str) =>
    String(str)
      .replaceAll("&", "&amp;")
      .replaceAll("<", "&lt;")
      .replaceAll(">", "&gt;")
      .replaceAll('"', "&quot;");

  const closePopovers = () => {
    state.openPopover = null;
    ["folderPopover", "filePopover", "agentPopover", "modePopover"].forEach((id) => $(id).classList.add("hidden"));
  };

  const renderViews = () => {
    document.querySelectorAll("#railNav .rail-item").forEach((btn) => {
      const v = btn.getAttribute("data-view");
      btn.classList.toggle("active", v === state.activeView);
      const tip = dict().railTips[v];
      if (tip) {
        btn.title = tip;
        btn.setAttribute("aria-label", tip);
      }
    });

    $("homeView").classList.toggle("hidden", state.activeView !== "home");
    $("skillsView").classList.toggle("hidden", state.activeView !== "skills");
    $("schedulesView").classList.toggle("hidden", state.activeView !== "schedules");
    $("settingsView").classList.toggle("hidden", state.activeView !== "settings");

    $("homeView").classList.toggle("task-sidebar-collapsed", state.taskSidebarCollapsed);
    $("homeView").classList.toggle("drawer-closed", !state.drawerOpen);
    $("expandTaskSidebarBtn").classList.toggle("hidden", !state.taskSidebarCollapsed);
    $("toggleDrawerBtn").classList.toggle("active", state.drawerOpen);
  };

  const renderI18n = () => {
    const d = dict();
    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (key && typeof d[key] === "string") el.textContent = d[key];
    });
    $("toggleLangBtn").textContent = state.lang === "zh-CN" ? "EN" : "中";
    $("drawerToggleLabel").textContent = d.drawerLabel;
    $("promptInput").placeholder = d.placeholder;
    const profile = getProfile();
    $("userAvatar").textContent = getInitials(profile.name);
    $("openProfileBtn").title = `${profile.name} · ${profile.role}`;
  };

  const renderTaskNav = () => {
    const activeTask = getTask();
    const groups = ["today", "yesterday"];
    const groupLabels = dict().groups;

    $("taskNav").innerHTML = groups
      .map((groupKey) => {
        const items = data.tasks.filter((t) => t.group === groupKey);
        if (items.length === 0) return "";
        return `
          <div class="task-group">
            <div class="task-group-label">${escapeHtml(groupLabels[groupKey] ?? groupKey)}</div>
            ${items
              .map((task) => {
                const isActive = !state.isDraftMode && activeTask?.id === task.id;
                const folder = getFolderById(task.folderId);
                const agent = data.agents.find((a) => a.id === task.agentId);
                return `
                  <button class="task-row ${isActive ? "active" : ""}" data-task-id="${task.id}" type="button">
                    <div class="task-row-top">
                      <span class="dot dot-${task.status}"></span>
                      <span class="task-row-title">${escapeHtml(task.title)}</span>
                    </div>
                    <div class="task-row-sub">
                      <span class="task-agent-tag">${escapeHtml(agent ? agent.name : "Peony")}</span>
                      <span class="task-folder-name">${escapeHtml(folder.name)}</span>
                    </div>
                  </button>
                `;
              })
              .join("")}
          </div>
        `;
      })
      .join("");

    $("taskNav").querySelectorAll("[data-task-id]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.selectedTaskId = btn.getAttribute("data-task-id");
        state.isDraftMode = false;
        state.selectedArtifactId = null;
        renderAll();
      });
    });
  };

  const renderStageHeader = () => {
    const folder = getActiveFolder();
    const task = getTask();
    $("stageTitle").textContent = task ? task.title : dict().newTask;
    $("stageFolderPill").textContent = folder.name;

    const count = task ? (task.artifacts?.length ?? 0) + (task.changes?.filter((c) => !c.restored).length ?? 0) : 0;
    const badge = $("drawerBadge");
    if (count > 0) {
      badge.textContent = String(count);
      badge.classList.remove("hidden");
    } else {
      badge.classList.add("hidden");
    }
  };

  const renderStageBody = () => {
    const task = getTask();
    const profile = getProfile();
    const container = $("stageInner");

    if (!task) {
      const d = dict();
      container.innerHTML = `
        <div class="welcome-view">
          <h2 class="welcome-title">${d.welcomeGreeting}${escapeHtml(profile.name)}，${d.welcomeSuffix}</h2>
          <p class="welcome-sub">${d.welcomeSub}</p>
          <div class="suggestion-grid">
            ${d.suggestions
              .map(
                (s) => `
              <button class="suggestion-card" data-suggestion="${escapeHtml(s.desc)}" type="button">
                <strong>${escapeHtml(s.title)}</strong>
                <span>${escapeHtml(s.desc)}</span>
              </button>`
              )
              .join("")}
          </div>
        </div>
      `;
      container.querySelectorAll("[data-suggestion]").forEach((btn) => {
        btn.addEventListener("click", () => {
          $("promptInput").value = btn.getAttribute("data-suggestion");
          updateSendButton();
          $("promptInput").focus();
        });
      });
      return;
    }

    const entriesHtml = task.entries
      .map((entry) => {
        if (entry.type === "user") {
          const filesHtml = entry.contexts?.length
            ? `<div class="msg-context-row">${entry.contexts
                .map((f) => `<span class="file-tag">${escapeHtml(f)}</span>`)
                .join("")}</div>`
            : "";
          return `<div class="msg-user">${filesHtml}<div>${escapeHtml(entry.body)}</div></div>`;
        }
        if (entry.type === "step") {
          return `
            <details class="step-item">
              <summary><span class="step-check">✓</span><span>${escapeHtml(entry.summary)}</span></summary>
              <div class="step-detail">${escapeHtml(entry.detail)}</div>
            </details>
          `;
        }
        if (entry.type === "confirm") {
          return `
            <div class="confirm-card ${entry.resolved ? "resolved" : ""}">
              <div class="confirm-title">${entry.resolved ? escapeHtml(entry.decisionText) : escapeHtml(entry.title)}</div>
              <p class="confirm-desc">${escapeHtml(entry.desc)}</p>
              <div class="confirm-preview">${escapeHtml(entry.preview)}</div>
              ${
                entry.resolved
                  ? ""
                  : `<div class="confirm-actions">
                      <button class="btn-primary" data-confirm="once" data-id="${entry.id}" type="button">允许执行</button>
                      <button class="btn-secondary" data-confirm="session" data-id="${entry.id}" type="button">本次任务都允许</button>
                      <button class="btn-ghost-danger" data-confirm="deny" data-id="${entry.id}" type="button">先不执行</button>
                    </div>`
              }
            </div>
          `;
        }
        return `
          <div class="msg-assistant">
            <div class="msg-assistant-head">${escapeHtml(entry.agentName || "Peony")}</div>
            <div class="msg-assistant-body">${escapeHtml(entry.body)}</div>
          </div>
        `;
      })
      .join("");

    const artifactShortcuts =
      task.artifacts?.length > 0
        ? `<div class="inline-artifact-bar">
            ${task.artifacts
              .map(
                (a) => `
              <button class="inline-artifact-chip" data-open-art="${a.id}" type="button">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
                  <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/>
                  <polyline points="14 2 14 8 20 8"/>
                </svg>
                <span>查看 ${escapeHtml(a.label)}</span>
              </button>`
              )
              .join("")}
          </div>`
        : "";

    container.innerHTML = entriesHtml + artifactShortcuts;

    container.querySelectorAll("[data-confirm]").forEach((btn) => {
      btn.addEventListener("click", () => handleConfirm(btn.getAttribute("data-id"), btn.getAttribute("data-confirm")));
    });

    container.querySelectorAll("[data-open-art]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.selectedArtifactId = btn.getAttribute("data-open-art");
        state.drawerTab = "artifacts";
        state.drawerOpen = true;
        renderAll();
      });
    });
  };

  const handleConfirm = (confirmId, action) => {
    const task = getTask();
    if (!task) return;
    const item = task.entries.find((e) => e.type === "confirm" && e.id === confirmId);
    if (!item || item.resolved) return;

    item.resolved = true;
    if (action === "deny") {
      item.decisionText = "已取消该操作";
      task.status = "completed";
      task.entries.push({
        type: "assistant",
        agentName: "Peony",
        body: "好的，我没有修改任何文件。如果你只想先看看整理思路或表格结构，随时告诉我。",
      });
      showToast("已取消执行");
    } else {
      item.decisionText = action === "session" ? "已允许（本次任务自动放行）" : "已允许执行";
      if (action === "session") task.mode = "auto";
      task.status = "completed";
      task.entries.push(
        {
          type: "step",
          summary: "已剔除 14 条测试订单并生成「Q4 渠道汇总.xlsx」与「Q4 复盘报告.md」",
          detail: "全部原始数据均已自动备份，如需回退可在右侧「文件改动」中一键恢复。",
        },
        {
          type: "assistant",
          agentName: "Peony",
          body: "整理完成了。我已经把复盘报告和渠道汇总表放进了当前文件夹，你可以点击下方卡片直接预览，或在右侧查看改动详情。",
        }
      );
      state.drawerOpen = true;
      showToast("已完成整理，右侧可预览成果");
    }
    renderAll();
    $("stageScroll").scrollTop = $("stageScroll").scrollHeight;
  };

  const renderComposerControls = () => {
    $("folderPickerLabel").textContent = getActiveFolder().name;
    const activeAgent = data.agents.find((a) => a.id === getActiveAgentId()) ?? data.agents[0];
    $("agentPickerLabel").textContent = activeAgent.name;
    const activeMode = dict().modes.find((m) => m.id === getActiveMode()) ?? dict().modes[1];
    $("modePickerLabel").textContent = activeMode.label;

    const attachedEl = $("attachedFiles");
    if (state.attachedFiles.length === 0) {
      attachedEl.classList.add("hidden");
      attachedEl.innerHTML = "";
    } else {
      attachedEl.classList.remove("hidden");
      attachedEl.innerHTML = state.attachedFiles
        .map(
          (f) => `
          <span class="attached-chip">
            <span>${escapeHtml(f)}</span>
            <button type="button" data-remove-file="${escapeHtml(f)}" aria-label="移除">×</button>
          </span>`
        )
        .join("");
      attachedEl.querySelectorAll("[data-remove-file]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const name = btn.getAttribute("data-remove-file");
          state.attachedFiles = state.attachedFiles.filter((f) => f !== name);
          renderComposerControls();
        });
      });
    }
  };

  const renderPopover = (which) => {
    closePopovers();
    if (which === "folder") {
      const activeFolder = getActiveFolder();
      const el = $("folderPopover");
      el.innerHTML = `
        ${data.folders
          .map(
            (f) => `
          <button class="popover-item ${f.id === activeFolder.id ? "selected" : ""}" data-pick-folder="${f.id}" type="button">
            <span class="popover-item-title"><span>${escapeHtml(f.name)}</span>${f.id === activeFolder.id ? "<span>✓</span>" : ""}</span>
            <span class="popover-item-desc">${escapeHtml(f.path)}</span>
          </button>`
          )
          .join("")}
        <div class="popover-divider"></div>
        <button class="popover-item" id="addNewFolderOption" type="button">
          <span class="popover-item-title">+ ${escapeHtml(dict().addFolder)}</span>
        </button>
      `;
      el.classList.remove("hidden");
      el.querySelectorAll("[data-pick-folder]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const id = btn.getAttribute("data-pick-folder");
          const task = getTask();
          if (task) task.folderId = id;
          else state.draftFolderId = id;
          state.attachedFiles = [];
          closePopovers();
          renderAll();
        });
      });
      $("addNewFolderOption")?.addEventListener("click", () => {
        const idx = data.folders.length + 1;
        const folder = { id: `ws-${Date.now()}`, name: `个人资料库 ${idx}`, path: `~/Documents/Folder-${idx}`, files: ["会议纪要.md", "年度计划.xlsx"] };
        data.folders.push(folder);
        const task = getTask();
        if (task) task.folderId = folder.id;
        else state.draftFolderId = folder.id;
        state.attachedFiles = [];
        closePopovers();
        renderAll();
        showToast(`已选择文件夹：${folder.name}`);
      });
    } else if (which === "file") {
      const folder = getActiveFolder();
      const el = $("filePopover");
      el.innerHTML = folder.files
        .map(
          (f) => `
          <button class="popover-item ${state.attachedFiles.includes(f) ? "selected" : ""}" data-pick-file="${escapeHtml(f)}" type="button">
            <span class="popover-item-title">${escapeHtml(f)}</span>
          </button>`
        )
        .join("");
      el.classList.remove("hidden");
      el.querySelectorAll("[data-pick-file]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const f = btn.getAttribute("data-pick-file");
          if (!state.attachedFiles.includes(f)) state.attachedFiles.push(f);
          closePopovers();
          renderComposerControls();
          $("promptInput").focus();
        });
      });
    } else if (which === "agent") {
      const activeId = getActiveAgentId();
      const el = $("agentPopover");
      el.innerHTML = `
        ${data.agents
          .map(
            (a) => `
          <button class="popover-item ${a.id === activeId ? "selected" : ""}" data-pick-agent="${a.id}" type="button" ${!a.available ? "disabled" : ""}>
            <span class="popover-item-title"><span>${escapeHtml(a.name)}</span>${a.id === activeId ? "<span>✓</span>" : ""}</span>
            <span class="popover-item-desc">${escapeHtml(a.desc)}</span>
          </button>`
          )
          .join("")}
        <div class="popover-divider"></div>
        <button class="popover-item" id="createAgentFromPopoverBtn" type="button">
          <span class="popover-item-title">+ 设计新智能体</span>
          <span class="popover-item-desc">自定义角色说明、模型与常用技能</span>
        </button>
      `;
      el.classList.remove("hidden");
      el.querySelectorAll("[data-pick-agent]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const id = btn.getAttribute("data-pick-agent");
          const task = getTask();
          if (task) task.agentId = id;
          else state.draftAgentId = id;
          closePopovers();
          renderTaskNav();
          renderComposerControls();
          const picked = data.agents.find((a) => a.id === id);
          showToast(`已切换智能体：${picked?.name ?? id}`);
        });
      });
      $("createAgentFromPopoverBtn")?.addEventListener("click", () => {
        closePopovers();
        state.activeView = "settings";
        state.settingsSection = "agents";
        state.editingAgentId = "new";
        renderAll();
      });
    } else if (which === "mode") {
      const activeMode = getActiveMode();
      const el = $("modePopover");
      el.innerHTML = dict().modes
        .map(
          (m) => `
          <button class="popover-item ${m.id === activeMode ? "selected" : ""}" data-pick-mode="${m.id}" type="button">
            <span class="popover-item-title"><span>${escapeHtml(m.label)}</span>${m.id === activeMode ? "<span>✓</span>" : ""}</span>
            <span class="popover-item-desc">${escapeHtml(m.desc)}</span>
          </button>`
        )
        .join("");
      el.classList.remove("hidden");
      el.querySelectorAll("[data-pick-mode]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const mode = btn.getAttribute("data-pick-mode");
          const task = getTask();
          if (task) task.mode = mode;
          else state.draftMode = mode;
          closePopovers();
          renderComposerControls();
        });
      });
    }
    state.openPopover = which;
  };

  const renderDrawer = () => {
    const task = getTask();
    const d = dict();
    document.querySelectorAll(".drawer-tab").forEach((btn) => {
      btn.classList.toggle("active", btn.getAttribute("data-tab") === state.drawerTab);
    });

    const body = $("drawerBody");
    if (!task) {
      body.innerHTML = `<div class="empty-drawer">${d.emptyArtifacts}</div>`;
      return;
    }

    if (state.drawerTab === "artifacts") {
      if (!task.artifacts || task.artifacts.length === 0) {
        body.innerHTML = `<div class="empty-drawer">${d.emptyArtifacts}</div>`;
        return;
      }
      const active = task.artifacts.find((a) => a.id === state.selectedArtifactId) ?? task.artifacts[0];
      state.selectedArtifactId = active.id;

      const pills = task.artifacts
        .map((a) => `<button class="artifact-pill ${a.id === active.id ? "active" : ""}" data-art="${a.id}" type="button">${escapeHtml(a.label)}</button>`)
        .join("");

      const contentHtml =
        active.type === "markdown"
          ? `<h3>${escapeHtml(active.content.heading)}</h3><p>${escapeHtml(active.content.summary)}</p><ul>${active.content.bullets.map((b) => `<li>${escapeHtml(b)}</li>`).join("")}</ul>`
          : `<table class="clean-table"><thead><tr>${active.columns.map((c) => `<th>${escapeHtml(c)}</th>`).join("")}</tr></thead><tbody>${active.rows.map((r) => `<tr>${r.map((cell) => `<td>${escapeHtml(cell)}</td>`).join("")}</tr>`).join("")}</tbody></table>`;

      body.innerHTML = `
        <div class="artifact-pills">${pills}</div>
        <div class="doc-card">
          <div class="doc-card-head">
            <span>${escapeHtml(active.path)}</span>
            <button class="btn-secondary" id="openNativeBtn" type="button" style="padding:4px 10px;font-size:12px;">${d.openNative}</button>
          </div>
          <div class="doc-card-body">${contentHtml}</div>
        </div>
      `;

      body.querySelectorAll("[data-art]").forEach((btn) => {
        btn.addEventListener("click", () => {
          state.selectedArtifactId = btn.getAttribute("data-art");
          renderDrawer();
        });
      });
      $("openNativeBtn")?.addEventListener("click", () => showToast(`已调用系统应用打开 ${active.path}`));
      return;
    }

    if (!task.changes || task.changes.length === 0) {
      body.innerHTML = `<div class="empty-drawer">${d.emptyChanges}</div>`;
      return;
    }

    const activeCount = task.changes.filter((c) => !c.restored).length;
    body.innerHTML = `
      <div class="restore-banner">
        <div><strong>${d.restoreBannerTitle}</strong><span>${d.restoreBannerDesc}</span></div>
        <button class="btn-ghost-danger" id="restoreAllBtn" type="button" ${activeCount === 0 ? "disabled" : ""}>${d.restoreAll}</button>
      </div>
      ${task.changes
        .map(
          (c) => `
        <div class="change-card">
          <div class="change-head">
            <span class="change-name">${escapeHtml(c.path)}</span>
            <div class="row-actions">
              <span class="badge ${c.restored ? "badge-restored" : c.type === "added" ? "badge-added" : "badge-modified"}">${c.restored ? "已恢复" : c.type === "added" ? "新增" : "修改"}</span>
              ${c.restored ? "" : `<button class="btn-secondary" data-restore="${c.id}" type="button" style="padding:3px 9px;font-size:12px;">${d.restoreOne}</button>`}
            </div>
          </div>
          <pre class="diff-lines">${c.diff.map((l) => `<span class="diff-${l.changeType}">${escapeHtml(l.text)}</span>`).join("")}</pre>
        </div>`
        )
        .join("")}
    `;

    $("restoreAllBtn")?.addEventListener("click", () => {
      task.changes.forEach((c) => (c.restored = true));
      renderAll();
      showToast("已恢复本次任务的全部文件");
    });

    body.querySelectorAll("[data-restore]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const c = task.changes.find((item) => item.id === btn.getAttribute("data-restore"));
        if (c) {
          c.restored = true;
          renderAll();
          showToast(`已恢复 ${c.path}`);
        }
      });
    });
  };

  /* 独立页面：技能和工具（二级菜单：技能列表 / 技能目录 / 常用工具 / 外部连接） */
  const renderSkillsPage = () => {
    document.querySelectorAll("#skillsNav .settings-nav-item").forEach((btn) => {
      btn.classList.toggle("active", btn.getAttribute("data-skills-section") === state.skillsSection);
    });

    const el = $("skillsPageContent");
    const totalSkills = data.skillPaths.filter((p) => p.enabled).reduce((sum, p) => sum + p.count, 0);

    if (state.skillsSection === "skills") {
      el.innerHTML = `
        <div class="page-section-head">
          <div>
            <h2>技能列表</h2>
            <p>已从本地技能目录自动发现 ${totalSkills} 项技能，按需开关即可在任务中生效</p>
          </div>
          <div class="row-actions">
            <button class="btn-secondary" id="gotoSkillPathsBtn" type="button">管理技能目录</button>
            <button class="btn-primary" id="rescanSkillsBtn" type="button">重新扫描</button>
          </div>
        </div>
        ${state.skills
          .map(
            (s) => `
          <div class="pref-row">
            <div>
              <h4>${escapeHtml(s.name)}</h4>
              <p>${escapeHtml(s.desc)}</p>
            </div>
            <button class="btn-secondary" data-skill="${s.id}" type="button" style="padding:5px 11px;font-size:12px;">${s.enabled ? "已开启" : "已关闭"}</button>
          </div>`
          )
          .join("")}
      `;

      $("gotoSkillPathsBtn").addEventListener("click", () => {
        state.skillsSection = "paths";
        renderSkillsPage();
      });
      $("rescanSkillsBtn").addEventListener("click", () => showToast(`扫描完成，共发现 ${totalSkills} 个可用技能`));
      el.querySelectorAll("[data-skill]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const item = state.skills.find((s) => s.id === btn.getAttribute("data-skill"));
          if (item) {
            item.enabled = !item.enabled;
            renderSkillsPage();
          }
        });
      });
      return;
    }

    if (state.skillsSection === "paths") {
      el.innerHTML = `
        <div class="page-section-head">
          <div>
            <h2>技能目录</h2>
            <p>配置一个或多个本地 Skill 文件夹路径，智能体会自动加载其中的技能</p>
          </div>
          <button class="btn-secondary" id="rescanSkillsBtn" type="button">重新扫描（共 ${totalSkills} 项）</button>
        </div>

        <div class="studio-group">
          <h3 class="studio-group-title">已配置的本地路径</h3>
          <div class="path-add-bar">
            <input class="form-input" id="newSkillPathInput" placeholder="输入本地技能目录路径，例如：~/Documents/MySkills" />
            <button class="btn-primary" id="addSkillPathBtn" type="button">+ 添加路径</button>
          </div>
          <div class="path-list">
            ${data.skillPaths
              .map(
                (sp) => `
              <div class="path-row">
                <div class="path-row-left">
                  <span class="path-code">${escapeHtml(sp.path)}</span>
                  <span class="path-meta">${sp.builtIn ? "默认目录 · " : ""}发现 ${sp.count} 个技能${sp.enabled ? "" : "（已停用）"}</span>
                </div>
                <div class="row-actions">
                  <button class="btn-secondary" data-toggle-sp="${sp.id}" type="button" style="padding:4px 10px;font-size:12px;">${sp.enabled ? "已启用" : "已停用"}</button>
                  ${sp.builtIn ? "" : `<button class="btn-ghost-danger" data-remove-sp="${sp.id}" type="button" style="padding:4px 9px;font-size:12px;">移除</button>`}
                </div>
              </div>`
              )
              .join("")}
          </div>
        </div>
      `;

      $("rescanSkillsBtn").addEventListener("click", () => showToast(`扫描完成，共发现 ${totalSkills} 个可用技能`));
      $("addSkillPathBtn").addEventListener("click", () => {
        const raw = $("newSkillPathInput").value.trim();
        const nextPath = raw || `~/Documents/Team-Skills-${data.skillPaths.length + 1}`;
        if (data.skillPaths.some((p) => p.path === nextPath)) {
          showToast("该路径已在列表中");
          return;
        }
        data.skillPaths.push({ id: `sp-${Date.now()}`, path: nextPath, count: 3, enabled: true, builtIn: false });
        renderSkillsPage();
        showToast(`已添加技能路径：${nextPath}`);
      });
      el.querySelectorAll("[data-toggle-sp]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const sp = data.skillPaths.find((p) => p.id === btn.getAttribute("data-toggle-sp"));
          if (sp) {
            sp.enabled = !sp.enabled;
            renderSkillsPage();
            showToast(sp.enabled ? `已启用路径：${sp.path}` : `已停用路径：${sp.path}`);
          }
        });
      });
      el.querySelectorAll("[data-remove-sp]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const id = btn.getAttribute("data-remove-sp");
          const idx = data.skillPaths.findIndex((p) => p.id === id);
          if (idx >= 0) {
            const removed = data.skillPaths[idx];
            data.skillPaths.splice(idx, 1);
            renderSkillsPage();
            showToast(`已移除路径：${removed.path}`);
          }
        });
      });
      return;
    }

    if (state.skillsSection === "tools") {
      el.innerHTML = `
        <div class="page-section-head">
          <div>
            <h2>常用工具</h2>
            <p>控制智能体在完成任务时可以调用的本机与联网基础能力</p>
          </div>
        </div>
        ${data.builtinTools
          .map(
            (t) => `
          <div class="pref-row">
            <div>
              <h4>${escapeHtml(t.name)}</h4>
              <p>${escapeHtml(t.desc)}</p>
            </div>
            <button class="btn-secondary" data-tool="${t.id}" type="button" style="padding:5px 11px;font-size:12px;">${t.enabled ? "已开启" : "已关闭"}</button>
          </div>`
          )
          .join("")}
      `;

      el.querySelectorAll("[data-tool]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const item = data.builtinTools.find((t) => t.id === btn.getAttribute("data-tool"));
          if (item) {
            item.enabled = !item.enabled;
            renderSkillsPage();
            showToast(item.enabled ? `已开启：${item.name}` : `已关闭：${item.name}`);
          }
        });
      });
      return;
    }

    if (state.skillsSection === "mcp") {
      const formHtml = state.creatingMcp
        ? `
          <div class="studio-group">
            <div class="section-bar">
              <h3 style="color:var(--text);font-size:14px;">添加 MCP 服务</h3>
              <button class="btn-secondary" id="cancelMcpBtn" type="button" style="padding:4px 10px;font-size:12px;">取消</button>
            </div>
            <div class="form-grid">
              <div class="form-field">
                <label for="mcpNameInput">服务名称</label>
                <input class="form-input" id="mcpNameInput" placeholder="例如：企业知识库 MCP" />
              </div>
              <div class="form-field">
                <label for="mcpTypeSelect">接入方式</label>
                <select class="form-select" id="mcpTypeSelect">
                  <option value="本地进程">本地进程（Stdio）</option>
                  <option value="远程地址">远程地址（HTTP / SSE）</option>
                </select>
              </div>
            </div>
            <div class="form-field">
              <label for="mcpEndpointInput">启动命令或服务地址</label>
              <input class="form-input" id="mcpEndpointInput" placeholder="例如：npx -y @modelcontextprotocol/server-github 或 https://..." />
            </div>
            <div class="profile-actions">
              <span class="profile-hint">接入后将自动发现该服务提供的工具，供所有智能体调用</span>
              <button class="btn-primary" id="saveMcpBtn" type="button">保存并连接</button>
            </div>
          </div>
        `
        : "";

      el.innerHTML = `
        <div class="page-section-head">
          <div>
            <h2>MCP 服务</h2>
            <p>接入标准 MCP（Model Context Protocol）工具服务，扩展智能体的本地与外部能力</p>
          </div>
          ${state.creatingMcp ? "" : `<button class="btn-primary" id="openNewMcpBtn" type="button">+ 添加 MCP</button>`}
        </div>

        ${formHtml}

        ${data.mcpServers
          .map(
            (m) => `
          <div class="path-row">
            <div class="path-row-left">
              <div class="schedule-title-row">
                <strong style="font-size:13.5px;">${escapeHtml(m.name)}</strong>
                <span class="mini-pill">${escapeHtml(m.type)}</span>
                <span class="badge ${m.enabled ? "badge-added" : "badge-restored"}">${m.enabled ? `已连接 · ${m.toolsCount} 个工具` : "已停用"}</span>
              </div>
              <span class="path-code" style="font-size:12px;color:var(--text-muted);">${escapeHtml(m.endpoint)}</span>
            </div>
            <div class="row-actions">
              <button class="btn-secondary" data-test-mcp="${m.id}" type="button" style="padding:4px 10px;font-size:12px;">测试</button>
              <button class="btn-secondary" data-toggle-mcp="${m.id}" type="button" style="padding:4px 10px;font-size:12px;">${m.enabled ? "已开启" : "已停用"}</button>
              <button class="btn-ghost-danger" data-del-mcp="${m.id}" type="button" style="padding:4px 9px;font-size:12px;">移除</button>
            </div>
          </div>`
          )
          .join("")}
      `;

      $("openNewMcpBtn")?.addEventListener("click", () => {
        state.creatingMcp = true;
        renderSkillsPage();
      });
      $("cancelMcpBtn")?.addEventListener("click", () => {
        state.creatingMcp = false;
        renderSkillsPage();
      });
      $("saveMcpBtn")?.addEventListener("click", () => {
        const name = $("mcpNameInput").value.trim();
        const endpoint = $("mcpEndpointInput").value.trim();
        if (!name || !endpoint) {
          showToast("请填写服务名称和命令/地址");
          return;
        }
        data.mcpServers.unshift({
          id: `mcp-${Date.now()}`,
          name,
          type: $("mcpTypeSelect").value,
          endpoint,
          toolsCount: 5,
          enabled: true,
        });
        state.creatingMcp = false;
        renderSkillsPage();
        showToast(`已接入 MCP 服务：${name}`);
      });
      el.querySelectorAll("[data-test-mcp]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const item = data.mcpServers.find((m) => m.id === btn.getAttribute("data-test-mcp"));
          if (item) showToast(`连接正常：${item.name}（共 ${item.toolsCount} 个可用工具）`);
        });
      });
      el.querySelectorAll("[data-toggle-mcp]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const item = data.mcpServers.find((m) => m.id === btn.getAttribute("data-toggle-mcp"));
          if (item) {
            item.enabled = !item.enabled;
            renderSkillsPage();
            showToast(item.enabled ? `已开启：${item.name}` : `已停用：${item.name}`);
          }
        });
      });
      el.querySelectorAll("[data-del-mcp]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const id = btn.getAttribute("data-del-mcp");
          const idx = data.mcpServers.findIndex((m) => m.id === id);
          if (idx >= 0) {
            const removed = data.mcpServers[idx];
            data.mcpServers.splice(idx, 1);
            renderSkillsPage();
            showToast(`已移除 MCP 服务：${removed.name}`);
          }
        });
      });
      return;
    }

    el.innerHTML = `
      <div class="page-section-head">
        <div>
          <h2>外部连接</h2>
          <p>按需授权外部办公应用，让智能体直接读写云文档、笔记或日程</p>
        </div>
      </div>
      ${data.connectors
        .map(
          (c) => `
        <div class="pref-row">
          <div>
            <h4>${escapeHtml(c.name)}</h4>
            <p>${escapeHtml(c.desc)}</p>
          </div>
          <button class="${c.connected ? "btn-secondary" : "btn-primary"}" data-conn="${c.id}" type="button" style="padding:5px 12px;font-size:12px;">${c.connected ? "已连接" : "去连接"}</button>
        </div>`
        )
        .join("")}
    `;

    el.querySelectorAll("[data-conn]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const item = data.connectors.find((c) => c.id === btn.getAttribute("data-conn"));
        if (item) {
          item.connected = !item.connected;
          renderSkillsPage();
          showToast(item.connected ? `已连接：${item.name}` : `已断开：${item.name}`);
        }
      });
    });
  };

  /* 独立页面：定时任务（二级菜单：全部计划 / 运行中 / 已暂停 / 执行记录） */
  const renderSchedulesPage = () => {
    document.querySelectorAll("#schedulesNav .settings-nav-item").forEach((btn) => {
      btn.classList.toggle("active", btn.getAttribute("data-schedules-section") === state.schedulesSection);
    });

    const el = $("schedulesPageContent");

    if (state.schedulesSection === "history") {
      el.innerHTML = `
        <div class="page-section-head">
          <div>
            <h2>执行记录</h2>
            <p>查看最近定时任务的触发时间与生成的文档摘要</p>
          </div>
        </div>
        ${
          data.scheduleRuns.length === 0
            ? `<div class="empty-drawer">暂无执行记录</div>`
            : data.scheduleRuns
                .map(
                  (r) => `
              <div class="pref-row">
                <div>
                  <h4>${escapeHtml(r.scheduleName)}</h4>
                  <p>${escapeHtml(r.time)} · ${escapeHtml(r.summary)}</p>
                </div>
                <span class="badge badge-added">已完成</span>
              </div>`
                )
                .join("")
        }
      `;
      return;
    }

    const availableAgents = data.agents.filter((a) => a.available);
    const filteredSchedules =
      state.schedulesSection === "active"
        ? data.schedules.filter((s) => s.enabled)
        : state.schedulesSection === "paused"
          ? data.schedules.filter((s) => !s.enabled)
          : data.schedules;

    const sectionHeadings = {
      all: { title: "全部计划", desc: "按日、周或月自动执行周报汇总、资料调研、数据对账等重复工作" },
      active: { title: "运行中", desc: "当前已开启并会在到点时自动执行的定时计划" },
      paused: { title: "已暂停", desc: "暂时停用的计划，可随时恢复开启" },
    };
    const head = sectionHeadings[state.schedulesSection] ?? sectionHeadings.all;

    const formHtml = state.creatingSchedule
      ? `
        <div class="studio-group">
          <div class="section-bar">
            <h3 style="color:var(--text);font-size:14px;">新建定时任务</h3>
            <button class="btn-secondary" id="cancelScheduleBtn" type="button" style="padding:4px 10px;font-size:12px;">取消</button>
          </div>
          <div class="form-grid">
            <div class="form-field">
              <label for="schNameInput">任务名称</label>
              <input class="form-input" id="schNameInput" placeholder="例如：每周一汇总销售周报" />
            </div>
            <div class="form-field">
              <label for="schCadenceSelect">执行频率</label>
              <select class="form-select" id="schCadenceSelect">
                <option value="每天 09:00">每天 09:00</option>
                <option value="每个工作日 09:30">每个工作日 09:30</option>
                <option value="每周五 17:30">每周五 17:30</option>
                <option value="每月 1 日 10:00">每月 1 日 10:00</option>
              </select>
            </div>
            <div class="form-field">
              <label for="schAgentSelect">使用的智能体</label>
              <select class="form-select" id="schAgentSelect">
                ${availableAgents.map((a) => `<option value="${a.id}">${escapeHtml(a.name)}</option>`).join("")}
              </select>
            </div>
            <div class="form-field">
              <label for="schFolderSelect">目标文件夹</label>
              <select class="form-select" id="schFolderSelect">
                ${data.folders.map((f) => `<option value="${f.id}">${escapeHtml(f.name)}</option>`).join("")}
              </select>
            </div>
          </div>
          <div class="form-field">
            <label for="schPromptInput">到点自动执行的内容</label>
            <textarea class="form-textarea" id="schPromptInput" placeholder="描述定时触发时要智能体完成的工作……"></textarea>
          </div>
          <div class="profile-actions">
            <span class="profile-hint">定时任务将在本机按计划自动运行并把成果保存到目标文件夹</span>
            <button class="btn-primary" id="saveScheduleBtn" type="button">保存定时任务</button>
          </div>
        </div>
      `
      : "";

    el.innerHTML = `
      <div class="page-section-head">
        <div>
          <h2>${head.title}</h2>
          <p>${head.desc}</p>
        </div>
        ${state.creatingSchedule ? "" : `<button class="btn-primary" id="openNewScheduleBtn" type="button">+ 添加定时任务</button>`}
      </div>

      ${formHtml}

      ${
        filteredSchedules.length === 0
          ? `<div class="empty-drawer">当前分类下还没有定时任务</div>`
          : filteredSchedules
              .map((sch) => {
                const agent = data.agents.find((a) => a.id === sch.agentId);
                const folder = getFolderById(sch.folderId);
                return `
                  <article class="schedule-card">
                    <div class="schedule-top">
                      <div class="schedule-title-row">
                        <h4>${escapeHtml(sch.name)}</h4>
                        <span class="badge ${sch.enabled ? "badge-added" : "badge-restored"}">${escapeHtml(sch.cadence)}</span>
                        <span class="mini-pill">${escapeHtml(agent ? agent.name : "Peony")}</span>
                        <span class="mini-pill">${escapeHtml(folder.name)}</span>
                      </div>
                      <div class="row-actions">
                        <button class="btn-secondary" data-run-sch="${sch.id}" type="button" style="padding:4px 10px;font-size:12px;">立即运行</button>
                        <button class="btn-secondary" data-toggle-sch="${sch.id}" type="button" style="padding:4px 10px;font-size:12px;">${sch.enabled ? "已开启" : "已暂停"}</button>
                        <button class="btn-ghost-danger" data-del-sch="${sch.id}" type="button" style="padding:4px 9px;font-size:12px;">删除</button>
                      </div>
                    </div>
                    <p class="schedule-prompt">${escapeHtml(sch.prompt)}</p>
                    <div class="schedule-meta">
                      <span>上次运行：${escapeHtml(sch.lastRun)}</span>
                      <span>${sch.enabled ? "等待下次计划触发" : "已暂停"}</span>
                    </div>
                  </article>
                `;
              })
              .join("")
      }
    `;

    $("openNewScheduleBtn")?.addEventListener("click", () => {
      state.creatingSchedule = true;
      renderSchedulesPage();
    });

    $("cancelScheduleBtn")?.addEventListener("click", () => {
      state.creatingSchedule = false;
      renderSchedulesPage();
    });

    $("saveScheduleBtn")?.addEventListener("click", () => {
      const name = $("schNameInput").value.trim();
      const prompt = $("schPromptInput").value.trim();
      if (!name || !prompt) {
        showToast("请填写任务名称和执行内容");
        return;
      }
      data.schedules.unshift({
        id: `sch-${Date.now()}`,
        name,
        cadence: $("schCadenceSelect").value,
        agentId: $("schAgentSelect").value,
        folderId: $("schFolderSelect").value,
        prompt,
        enabled: true,
        lastRun: "尚未运行",
      });
      state.creatingSchedule = false;
      if (state.schedulesSection === "paused") state.schedulesSection = "all";
      renderSchedulesPage();
      showToast(`已添加定时任务：${name}`);
    });

    el.querySelectorAll("[data-run-sch]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const sch = data.schedules.find((s) => s.id === btn.getAttribute("data-run-sch"));
        if (!sch) return;
        sch.lastRun = "刚刚 · 已手动触发并完成";
        data.scheduleRuns.unshift({
          id: `run-${Date.now()}`,
          scheduleName: sch.name,
          time: "刚刚",
          status: "success",
          summary: "手动触发执行成功，已将最新成果保存到目标文件夹",
        });
        renderSchedulesPage();
        showToast(`已触发定时任务：${sch.name}`);
      });
    });

    el.querySelectorAll("[data-toggle-sch]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const sch = data.schedules.find((s) => s.id === btn.getAttribute("data-toggle-sch"));
        if (!sch) return;
        sch.enabled = !sch.enabled;
        renderSchedulesPage();
        showToast(sch.enabled ? `已开启：${sch.name}` : `已暂停：${sch.name}`);
      });
    });

    el.querySelectorAll("[data-del-sch]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const id = btn.getAttribute("data-del-sch");
        const idx = data.schedules.findIndex((s) => s.id === id);
        if (idx >= 0) {
          const removed = data.schedules[idx];
          data.schedules.splice(idx, 1);
          renderSchedulesPage();
          showToast(`已删除定时任务：${removed.name}`);
        }
      });
    });
  };

  /* 独立页面：设置（个人资料 / 智能体 / 模型与密钥 / 文件安全） */
  const renderSettings = () => {
    document.querySelectorAll("#settingsNav .settings-nav-item").forEach((btn) => {
      btn.classList.toggle("active", btn.getAttribute("data-section") === state.settingsSection);
    });

    const el = $("settingsContent");
    if (state.settingsSection === "profile") {
      const profile = getProfile();
      el.innerHTML = `
        <div class="page-section-head">
          <div>
            <h2>个人资料</h2>
            <p>让智能体知道当前是谁，以及你习惯的沟通与输出方式</p>
          </div>
          <select class="form-select" id="profileSwitcher" style="width:auto;min-width:156px;">
            ${data.profiles.map((p) => `<option value="${p.id}" ${p.id === profile.id ? "selected" : ""}>${escapeHtml(p.name)}</option>`).join("")}
          </select>
        </div>

        <div class="studio-group">
          <div class="profile-header-left">
            <span class="profile-avatar-lg">${escapeHtml(getInitials(profile.name))}</span>
            <div>
              <h4 style="margin:0 0 2px;font-size:15px;">${escapeHtml(profile.name)}</h4>
              <p style="margin:0;font-size:12.5px;color:var(--text-secondary);">${escapeHtml(profile.role)}</p>
            </div>
          </div>
          <div class="form-grid">
            <div class="form-field">
              <label for="profileNameInput">怎么称呼你</label>
              <input class="form-input" id="profileNameInput" value="${escapeHtml(profile.name)}" />
            </div>
            <div class="form-field">
              <label for="profileRoleInput">你的身份 / 岗位</label>
              <input class="form-input" id="profileRoleInput" value="${escapeHtml(profile.role)}" />
            </div>
          </div>
          <div class="form-field">
            <label for="profileToneSelect">偏好的沟通风格</label>
            <select class="form-select" id="profileToneSelect">
              <option value="concise" ${profile.tone === "concise" ? "selected" : ""}>简洁直接（先给结论，再给要点）</option>
              <option value="detailed" ${profile.tone === "detailed" ? "selected" : ""}>详尽细致（保留完整推理和背景）</option>
              <option value="formal" ${profile.tone === "formal" ? "selected" : ""}>商务正式（适合汇报和对外发送）</option>
            </select>
          </div>
          <div class="form-field">
            <label for="profileBioInput">希望智能体了解的背景</label>
            <textarea class="form-textarea" id="profileBioInput">${escapeHtml(profile.bio)}</textarea>
          </div>
          <div class="profile-actions">
            <span class="profile-hint">仅保存在本机，随时可修改或切换身份</span>
            <button class="btn-primary" id="saveProfileBtn" type="button">保存资料</button>
          </div>
        </div>
      `;

      $("profileSwitcher").addEventListener("change", (e) => {
        state.selectedProfileId = e.target.value;
        renderI18n();
        renderSettings();
        showToast(`已切换身份：${getProfile().name}`);
      });

      $("saveProfileBtn").addEventListener("click", () => {
        profile.name = $("profileNameInput").value.trim() || "未命名用户";
        profile.role = $("profileRoleInput").value.trim() || "个人用户";
        profile.tone = $("profileToneSelect").value;
        profile.bio = $("profileBioInput").value.trim();
        renderI18n();
        renderSettings();
        showToast("已保存个人资料，智能体将按此偏好协作");
      });
      return;
    }

    if (state.settingsSection === "agents") {
      if (state.editingAgentId) {
        const isNew = state.editingAgentId === "new";
        const target = isNew
          ? { name: "", desc: "", accent: "#5a45c6", model: state.models[0].name, instructions: "", skills: ["doc"] }
          : data.agents.find((a) => a.id === state.editingAgentId) ?? { name: "", desc: "", accent: "#5a45c6", model: state.models[0].name, instructions: "", skills: [] };

        const palette = ["#5a45c6", "#0d7c66", "#2563eb", "#c26d43", "#b83b5e", "#475569"];
        let draftAccent = target.accent || palette[0];

        el.innerHTML = `
          <div class="page-section-head">
            <div>
              <h2>${isNew ? "设计新智能体" : `编辑智能体 · ${escapeHtml(target.name)}`}</h2>
              <p>定制角色定位、偏好模型、工作要求与常用技能，右侧可实时预览</p>
            </div>
            <div class="row-actions">
              <button class="btn-secondary" id="cancelEditAgentBtn" type="button">返回列表</button>
              <button class="btn-primary" id="saveAgentBtn" type="button">${isNew ? "创建智能体" : "保存修改"}</button>
            </div>
          </div>

          <div class="agent-studio">
            <div class="studio-form">
              <div class="studio-group">
                <h3 class="studio-group-title">基础身份</h3>
                <div class="form-grid">
                  <div class="form-field">
                    <label for="agentNameInput">名称</label>
                    <input class="form-input" id="agentNameInput" placeholder="例如：合同审查助手" value="${escapeHtml(target.name)}" />
                  </div>
                  <div class="form-field">
                    <label for="agentModelSelect">使用模型</label>
                    <select class="form-select" id="agentModelSelect">
                      ${state.models.map((m) => `<option value="${escapeHtml(m.name)}" ${m.name === target.model ? "selected" : ""}>${escapeHtml(m.name)} · ${escapeHtml(m.provider)}</option>`).join("")}
                    </select>
                  </div>
                </div>
                <div class="form-field">
                  <label for="agentDescInput">一句话简介</label>
                  <input class="form-input" id="agentDescInput" placeholder="说明它最擅长帮你完成什么工作" value="${escapeHtml(target.desc)}" />
                </div>
                <div class="form-field">
                  <label>标识配色</label>
                  <div class="color-swatches" id="colorSwatches">
                    ${palette.map((hex) => `<button type="button" class="color-swatch ${hex === draftAccent ? "selected" : ""}" data-color="${hex}" style="background:${hex};"></button>`).join("")}
                  </div>
                </div>
              </div>

              <div class="studio-group">
                <h3 class="studio-group-title">工作说明与风格</h3>
                <div class="form-field">
                  <textarea class="form-textarea" id="agentInstructionsInput" style="min-height:110px;" placeholder="描述这个智能体的分析步骤、输出结构与语气偏好……">${escapeHtml(target.instructions || "")}</textarea>
                </div>
              </div>

              <div class="studio-group">
                <h3 class="studio-group-title">启用技能</h3>
                <div class="skill-check-grid">
                  ${state.skills
                    .map(
                      (s) => `
                    <label class="skill-check-item">
                      <input type="checkbox" value="${s.id}" ${(target.skills || []).includes(s.id) ? "checked" : ""} />
                      <span>${escapeHtml(s.name)}</span>
                    </label>`
                    )
                    .join("")}
                </div>
              </div>
            </div>

            <aside class="studio-preview">
              <span class="preview-label">实时预览</span>
              <div class="preview-hero">
                <span class="agent-badge-avatar" id="previewAvatar" style="background:${draftAccent};">${escapeHtml(getInitials(target.name || "智"))}</span>
                <div>
                  <h4 id="previewName" style="margin:0 0 2px;font-size:15px;">${escapeHtml(target.name || "未命名智能体")}</h4>
                  <span id="previewModel" style="font-size:12px;color:var(--text-muted);">${escapeHtml(target.model || state.models[0].name)}</span>
                </div>
              </div>
              <p id="previewDesc" class="agent-card-desc">${escapeHtml(target.desc || "填写简介后，这里会展示该智能体的工作定位。")}</p>
              <div class="mini-pills" id="previewSkills"></div>
              <div class="preview-bubble" id="previewInstructions">${escapeHtml(target.instructions || "在这里写下工作说明，智能体每次执行任务时都会遵循你的习惯。")}</div>
            </aside>
          </div>
        `;

        const syncPreview = () => {
          const nameVal = $("agentNameInput").value.trim() || "未命名智能体";
          const descVal = $("agentDescInput").value.trim() || "填写简介后，这里会展示该智能体的工作定位。";
          const modelVal = $("agentModelSelect").value;
          const instrVal = $("agentInstructionsInput").value.trim() || "在这里写下工作说明，智能体每次执行任务时都会遵循你的习惯。";
          const checked = Array.from(el.querySelectorAll(".skill-check-item input:checked")).map((i) => i.value);

          $("previewAvatar").textContent = getInitials(nameVal);
          $("previewAvatar").style.background = draftAccent;
          $("previewName").textContent = nameVal;
          $("previewModel").textContent = modelVal;
          $("previewDesc").textContent = descVal;
          $("previewInstructions").textContent = instrVal;
          $("previewSkills").innerHTML = checked
            .map((id) => state.skills.find((s) => s.id === id))
            .filter(Boolean)
            .map((s) => `<span class="mini-pill">${escapeHtml(s.name)}</span>`)
            .join("");
        };

        syncPreview();
        ["agentNameInput", "agentDescInput", "agentInstructionsInput"].forEach((id) => $(id).addEventListener("input", syncPreview));
        $("agentModelSelect").addEventListener("change", syncPreview);
        el.querySelectorAll(".skill-check-item input").forEach((chk) => chk.addEventListener("change", syncPreview));
        $("colorSwatches").querySelectorAll("[data-color]").forEach((btn) => {
          btn.addEventListener("click", () => {
            draftAccent = btn.getAttribute("data-color");
            $("colorSwatches").querySelectorAll("[data-color]").forEach((b) => b.classList.toggle("selected", b === btn));
            syncPreview();
          });
        });

        $("cancelEditAgentBtn").addEventListener("click", () => {
          state.editingAgentId = null;
          renderSettings();
        });

        $("saveAgentBtn").addEventListener("click", () => {
          const name = $("agentNameInput").value.trim();
          if (!name) {
            showToast("请先填写智能体名称");
            return;
          }
          const desc = $("agentDescInput").value.trim() || "自定义智能体";
          const model = $("agentModelSelect").value;
          const instructions = $("agentInstructionsInput").value.trim();
          const checkedSkills = Array.from(el.querySelectorAll(".skill-check-item input:checked")).map((i) => i.value);

          if (isNew) {
            const created = { id: `custom-${Date.now()}`, name, desc, accent: draftAccent, available: true, custom: true, model, instructions, skills: checkedSkills };
            data.agents.push(created);
            showToast(`已创建智能体：${name}`);
          } else {
            target.name = name;
            target.desc = desc;
            target.accent = draftAccent;
            target.model = model;
            target.instructions = instructions;
            target.skills = checkedSkills;
            showToast(`已保存智能体：${name}`);
          }
          state.editingAgentId = null;
          renderTaskNav();
          renderComposerControls();
          renderSettings();
        });
        return;
      }

      const customAgents = data.agents.filter((a) => a.custom);
      const builtinAgents = data.agents.filter((a) => !a.custom);

      el.innerHTML = `
        <div class="page-section-head">
          <div>
            <h2>智能体</h2>
            <p>管理你设计的专属智能体，或切换使用本机已安装的其他智能体</p>
          </div>
          <button class="btn-primary" id="newCustomAgentBtn" type="button">+ 设计新智能体</button>
        </div>

        <div class="section-bar"><h3>我设计的智能体</h3></div>
        <div class="agent-card-grid">
          ${customAgents
            .map(
              (a) => `
            <article class="agent-card">
              <div class="agent-card-top">
                <div class="agent-card-identity">
                  <span class="agent-badge-avatar" style="background:${a.accent || "#5a45c6"};">${escapeHtml(getInitials(a.name))}</span>
                  <div><h4>${escapeHtml(a.name)}</h4><span>${escapeHtml(a.model || "默认模型")}</span></div>
                </div>
                <span class="badge badge-added">自定义</span>
              </div>
              <p class="agent-card-desc">${escapeHtml(a.desc)}</p>
              <div class="agent-card-footer">
                <div class="mini-pills">
                  ${(a.skills || []).map((sid) => state.skills.find((s) => s.id === sid)).filter(Boolean).map((s) => `<span class="mini-pill">${escapeHtml(s.name)}</span>`).join("")}
                </div>
                <div class="row-actions">
                  <button class="btn-secondary" data-edit-agent="${a.id}" type="button" style="padding:4px 10px;font-size:12px;">编辑</button>
                  <button class="btn-ghost-danger" data-delete-agent="${a.id}" type="button" style="padding:4px 9px;font-size:12px;">删除</button>
                </div>
              </div>
            </article>`
            )
            .join("")}
        </div>

        <div class="section-bar"><h3>内置与本机智能体</h3></div>
        <div class="agent-card-grid">
          ${builtinAgents
            .map(
              (a) => `
            <article class="agent-card">
              <div class="agent-card-top">
                <div class="agent-card-identity">
                  <span class="agent-badge-avatar" style="background:${a.accent || "#5a45c6"};">${escapeHtml(getInitials(a.name))}</span>
                  <div><h4>${escapeHtml(a.name)}</h4><span>${a.id === "peony" ? "默认内置" : "外部接入"}</span></div>
                </div>
                <span class="badge ${a.available ? "badge-added" : "badge-restored"}">${a.available ? "可用" : "未安装"}</span>
              </div>
              <p class="agent-card-desc">${escapeHtml(a.desc)}</p>
            </article>`
            )
            .join("")}
        </div>
      `;

      $("newCustomAgentBtn").addEventListener("click", () => {
        state.editingAgentId = "new";
        renderSettings();
      });
      el.querySelectorAll("[data-edit-agent]").forEach((btn) => {
        btn.addEventListener("click", () => {
          state.editingAgentId = btn.getAttribute("data-edit-agent");
          renderSettings();
        });
      });
      el.querySelectorAll("[data-delete-agent]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const id = btn.getAttribute("data-delete-agent");
          const idx = data.agents.findIndex((a) => a.id === id);
          if (idx >= 0) {
            const removed = data.agents[idx];
            data.agents.splice(idx, 1);
            data.tasks.forEach((t) => {
              if (t.agentId === id) t.agentId = "peony";
            });
            if (state.draftAgentId === id) state.draftAgentId = "peony";
            renderTaskNav();
            renderComposerControls();
            renderSettings();
            showToast(`已删除智能体：${removed.name}`);
          }
        });
      });
      return;
    }

    if (state.settingsSection === "models") {
      el.innerHTML = `
        <div class="page-section-head">
          <div>
            <h2>模型与密钥</h2>
            <p>配置直连模型提供方，密钥仅加密保存在本机钥匙串中</p>
          </div>
        </div>
        ${state.models
          .map(
            (m) => `
          <div class="pref-row">
            <div><h4>${escapeHtml(m.name)}</h4><p>${escapeHtml(m.provider)} · 密钥保存在本机安全钥匙串中</p></div>
            <span class="badge badge-added">已连接</span>
          </div>`
          )
          .join("")}
      `;
      return;
    }

    el.innerHTML = `
      <div class="page-section-head">
        <div>
          <h2>文件安全</h2>
          <p>保护你的本地文件夹，确保每一次改动都可控、可撤销</p>
        </div>
      </div>
      <div class="pref-row">
        <div><h4>仅访问你选择的文件夹</h4><p>智能体默认只在当前绑定的文件夹内工作，不会读取其他目录。</p></div>
        <span class="badge badge-added">已开启</span>
      </div>
      <div class="pref-row">
        <div><h4>修改前自动备份原文件</h4><p>即使不是代码仓库，任何改动也能随时一键恢复原样。</p></div>
        <span class="badge badge-added">已开启</span>
      </div>
    `;
  };

  const enterDraftMode = () => {
    state.activeView = "home";
    state.isDraftMode = true;
    state.drawerOpen = false;
    state.attachedFiles = [];
    renderAll();
    $("promptInput").focus();
  };

  const updateSendButton = () => {
    $("sendBtn").disabled = $("promptInput").value.trim().length === 0;
  };

  const sendMessage = () => {
    const text = $("promptInput").value.trim();
    if (!text) return;

    const folder = getActiveFolder();
    let task = getTask();
    const agent = data.agents.find((a) => a.id === getActiveAgentId()) ?? data.agents[0];

    if (!task) {
      task = {
        id: `task-${Date.now()}`,
        group: "today",
        folderId: state.draftFolderId,
        title: text.slice(0, 26),
        agentId: state.draftAgentId,
        mode: state.draftMode,
        status: "running",
        entries: [],
        artifacts: [],
        changes: [],
      };
      data.tasks.unshift(task);
      state.selectedTaskId = task.id;
      state.isDraftMode = false;
    } else {
      task.status = "running";
    }

    task.entries.push({ type: "user", contexts: [...state.attachedFiles], body: text });
    state.attachedFiles = [];
    $("promptInput").value = "";
    $("promptInput").style.height = "auto";
    updateSendButton();
    renderAll();
    $("stageScroll").scrollTop = $("stageScroll").scrollHeight;

    setTimeout(() => {
      task.status = "completed";
      task.entries.push(
        {
          type: "step",
          summary: `已结合「${folder.name}」中的资料完成整理`,
          detail: `当前使用智能体：${agent.name}。已扫描文件夹内 ${folder.files.length} 个文件并生成初稿。`,
        },
        {
          type: "assistant",
          agentName: agent.name,
          body: "已按你的要求完成初步整理，并生成了一份文档草稿。你可以点击下方卡片预览，或继续告诉我需要调整的细节。",
        }
      );
      task.artifacts.unshift({
        id: `art-${Date.now()}`,
        label: "整理草稿.md",
        type: "markdown",
        path: "整理草稿.md",
        content: {
          heading: task.title,
          summary: `由 ${agent.name} 基于「${folder.name}」自动整理生成。`,
          bullets: ["已提炼文件夹内的核心要点，结构可直接用于汇报。", "如需导出为 Word 或表格，可以直接在下方继续追问。"],
        },
      });
      renderAll();
      $("stageScroll").scrollTop = $("stageScroll").scrollHeight;
    }, 650);
  };

  const renderAll = () => {
    renderViews();
    renderI18n();
    renderTaskNav();
    renderStageHeader();
    renderStageBody();
    renderComposerControls();
    renderDrawer();
    if (state.activeView === "skills") renderSkillsPage();
    if (state.activeView === "schedules") renderSchedulesPage();
    if (state.activeView === "settings") renderSettings();
    updateSendButton();
  };

  /* 一级导航绑定 */
  $("railBrandBtn").addEventListener("click", () => {
    state.activeView = "home";
    renderAll();
  });

  document.querySelectorAll("#railNav .rail-item").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.activeView = btn.getAttribute("data-view");
      state.editingAgentId = null;
      state.creatingSchedule = false;
      renderAll();
    });
  });

  $("openProfileBtn").addEventListener("click", () => {
    state.activeView = "settings";
    state.settingsSection = "profile";
    state.editingAgentId = null;
    renderAll();
  });

  $("toggleLangBtn").addEventListener("click", () => {
    state.lang = state.lang === "zh-CN" ? "en-US" : "zh-CN";
    renderAll();
  });

  $("toggleThemeBtn").addEventListener("click", () => {
    state.theme = state.theme === "light" ? "dark" : "light";
    document.documentElement.setAttribute("data-theme", state.theme);
  });

  /* 主页交互绑定 */
  $("toggleTaskSidebarBtn").addEventListener("click", () => {
    state.taskSidebarCollapsed = true;
    renderViews();
  });
  $("expandTaskSidebarBtn").addEventListener("click", () => {
    state.taskSidebarCollapsed = false;
    renderViews();
  });
  $("toggleDrawerBtn").addEventListener("click", () => {
    state.drawerOpen = !state.drawerOpen;
    renderViews();
  });
  $("closeDrawerBtn").addEventListener("click", () => {
    state.drawerOpen = false;
    renderViews();
  });
  $("newTaskBtn").addEventListener("click", enterDraftMode);

  $("folderPickerBtn").addEventListener("click", (e) => {
    e.stopPropagation();
    state.openPopover === "folder" ? closePopovers() : renderPopover("folder");
  });
  $("mentionBtn").addEventListener("click", (e) => {
    e.stopPropagation();
    state.openPopover === "file" ? closePopovers() : renderPopover("file");
  });
  $("agentPickerBtn").addEventListener("click", (e) => {
    e.stopPropagation();
    state.openPopover === "agent" ? closePopovers() : renderPopover("agent");
  });
  $("modePickerBtn").addEventListener("click", (e) => {
    e.stopPropagation();
    state.openPopover === "mode" ? closePopovers() : renderPopover("mode");
  });

  document.addEventListener("click", () => closePopovers());

  $("promptInput").addEventListener("input", (e) => {
    e.target.style.height = "auto";
    e.target.style.height = `${Math.min(e.target.scrollHeight, 160)}px`;
    updateSendButton();
  });
  $("promptInput").addEventListener("keydown", (e) => {
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      sendMessage();
    }
  });
  $("sendBtn").addEventListener("click", sendMessage);

  document.addEventListener("keydown", (e) => {
    if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === "n") {
      e.preventDefault();
      enterDraftMode();
    }
  });

  document.querySelectorAll(".drawer-tab").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.drawerTab = btn.getAttribute("data-tab");
      renderDrawer();
    });
  });

  document.querySelectorAll("#skillsNav .settings-nav-item").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.skillsSection = btn.getAttribute("data-skills-section");
      renderSkillsPage();
    });
  });

  document.querySelectorAll("#schedulesNav .settings-nav-item").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.schedulesSection = btn.getAttribute("data-schedules-section");
      state.creatingSchedule = false;
      renderSchedulesPage();
    });
  });

  document.querySelectorAll("#settingsNav .settings-nav-item").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.settingsSection = btn.getAttribute("data-section");
      state.editingAgentId = null;
      renderSettings();
    });
  });

  renderAll();
})();
