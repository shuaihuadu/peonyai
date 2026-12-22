import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { LoaderCircle, Plug } from "lucide-react";
import { AgentIcon } from "../components/agent-icon";
import { connectionTestFailureDetail, resources } from "../shared/i18n/resources";
import { viewCopy } from "../shared/i18n/view-copy";
import {
    hostClient,
    type ModelAuthenticationMethod,
    type ModelProviderConfig,
    type ModelApiFormat,
    type ModelEndpointType,
    type UserDefinedAgent,
    type UserProfile,
} from "../shared/network/host-client";
import { useAppStore, type SettingsSection } from "../stores/app-store";
import type { LocalService } from "../shared/network/use-local-service";

const PALETTE = [
    "#5a45c6",
    "#0d7c66",
    "#2563eb",
    "#c26d43",
    "#b83b5e",
    "#475569",
];
const INSTALLABLE_AGENT_IDS = new Set([
    "codex",
    "claude-code",
    "github-copilot",
    "pi-agent",
    "antigravity",
]);
const API_FORMATS: ModelApiFormat[] = [
    "OpenAIChatCompletions",
    "OpenAIResponses",
    "AnthropicMessages",
    "GeminiGenerateContent",
];
const ENDPOINT_TYPES: ModelEndpointType[] = [
    "Custom",
    "OpenAI",
    "Anthropic",
    "Google",
    "Azure",
];
const ENDPOINT_FORMATS: Record<ModelEndpointType, ModelApiFormat[]> = {
    Custom: API_FORMATS,
    OpenAI: ["OpenAIChatCompletions", "OpenAIResponses"],
    Anthropic: ["AnthropicMessages"],
    Google: ["GeminiGenerateContent"],
    Azure: ["OpenAIChatCompletions", "OpenAIResponses", "AnthropicMessages"],
};
const AUTHENTICATION_METHODS: ModelAuthenticationMethod[] = [
    "ApiKey",
    "AzureCli",
    "ClientSecret",
    "None",
    "DefaultAzureCredential",
];

const initialsOf = (name: string): string => {
    const trimmed = name.trim();
    if (!trimmed) return "P";
    return /^[a-zA-Z]/.test(trimmed)
        ? trimmed.slice(0, 2).toUpperCase()
        : trimmed.slice(0, 1);
};

export function SettingsView({ service }: { service: LocalService }) {
    const queryClient = useQueryClient();
    const { locale, settingsSection, setSettingsSection, showToast } =
        useAppStore();
    const t = resources[locale];
    const copy = viewCopy[locale];

    const profilesQuery = useQuery({
        queryKey: ["profiles"],
        queryFn: hostClient.listProfiles,
    });
    const workspaceQuery = useQuery({
        queryKey: ["workspace-settings"],
        queryFn: hostClient.getWorkspaceSettings,
    });
    const environmentsQuery = useQuery({
        queryKey: ["runtime-environments"],
        queryFn: hostClient.listEnvironments,
    });
    const agentsQuery = useQuery({
        queryKey: ["agents"],
        queryFn: hostClient.listAgents,
    });
    const agentUpdatesQuery = useQuery({
        queryKey: ["agent-updates"],
        queryFn: hostClient.checkAgentUpdates,
        enabled: settingsSection === "agents",
        staleTime: 5 * 60 * 1000,
    });
    const providersQuery = useQuery({
        queryKey: ["model-providers"],
        queryFn: hostClient.listModelProviders,
    });

    const profiles = profilesQuery.data ?? [];
    const activeProfile =
        profiles.find((p) => p.isActive) ?? profiles[0] ?? null;

    const [profileOverride, setProfileOverride] = useState<UserProfile | null>(
        null,
    );
    const profileDraft = profileOverride ?? activeProfile;
    const [installingAgentId, setInstallingAgentId] = useState<string | null>(
        null,
    );
    const [editingEnvId, setEditingEnvId] = useState<string | null>(null);
    const [envPathDraft, setEnvPathDraft] = useState<string>("");
    const [installingEnvId, setInstallingEnvId] = useState<string | null>(null);

    const [editingAgent, setEditingAgent] = useState<Omit<
        UserDefinedAgent,
        "updatedAt"
    > | null>(null);

    const [creatingProvider, setCreatingProvider] = useState(false);
    const [editingProvider, setEditingProvider] =
        useState<ModelProviderConfig | null>(null);
    const [savingProvider, setSavingProvider] = useState(false);
    const [providerSecretPending, setProviderSecretPending] = useState(false);
    const [testingProviderId, setTestingProviderId] = useState<string | null>(
        null,
    );
    const [providerName, setProviderName] = useState("");
    const [providerApiFormat, setProviderApiFormat] =
        useState<ModelApiFormat>("OpenAIResponses");
    const [providerEndpointType, setProviderEndpointType] =
        useState<ModelEndpointType>("OpenAI");
    const [providerBaseUrl, setProviderBaseUrl] = useState("");
    const [providerModel, setProviderModel] = useState("");
    const [providerSecret, setProviderSecret] = useState("");
    const [providerAuthenticationMethod, setProviderAuthenticationMethod] =
        useState<ModelAuthenticationMethod>("ApiKey");
    const [providerTenantId, setProviderTenantId] = useState("");
    const [providerSubscriptionId, setProviderSubscriptionId] = useState("");
    const [providerClientId, setProviderClientId] = useState("");

    const resetProvider = () => {
        setProviderSecretPending(false);
        setEditingProvider(null);
        setProviderName("");
        setProviderApiFormat("OpenAIResponses");
        setProviderEndpointType("OpenAI");
        setProviderBaseUrl("");
        setProviderModel("");
        setProviderSecret("");
        setProviderAuthenticationMethod("ApiKey");
        setProviderTenantId("");
        setProviderSubscriptionId("");
        setProviderClientId("");
        setCreatingProvider(false);
    };

    const editProvider = (provider: ModelProviderConfig) => {
        setProviderSecretPending(false);
        setEditingProvider(provider);
        setProviderName(provider.name);
        setProviderApiFormat(
            typeof provider.apiFormat === "number"
                ? API_FORMATS[provider.apiFormat]
                : provider.apiFormat,
        );
        setProviderEndpointType(
            typeof provider.endpointType === "number"
                ? ENDPOINT_TYPES[provider.endpointType]
                : provider.endpointType,
        );
        setProviderBaseUrl(provider.baseUrl ?? "");
        setProviderModel(provider.defaultModel);
        setProviderSecret("");
        setProviderAuthenticationMethod(
            typeof provider.authenticationMethod === "number"
                ? AUTHENTICATION_METHODS[provider.authenticationMethod]
                : provider.authenticationMethod,
        );
        setProviderTenantId(provider.tenantId ?? "");
        setProviderSubscriptionId(provider.subscriptionId ?? "");
        setProviderClientId(provider.clientId ?? "");
        setCreatingProvider(true);
    };

    const navItems: Array<{ id: SettingsSection; label: string }> = [
        { id: "profile", label: t.settings.navProfile },
        { id: "agents", label: t.settings.navAgents },
        { id: "models", label: t.settings.navModels },
        { id: "safety", label: t.settings.navSafety },
        { id: "connection", label: t.connection.title },
    ];

    const handleSaveProfile = async () => {
        if (!profileDraft) return;
        try {
            await hostClient.saveProfile({ ...profileDraft, isActive: true });
            setProfileOverride(null);
            await queryClient.invalidateQueries({ queryKey: ["profiles"] });
            showToast(copy.settings.profileSaved);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handleSelectDefaultWorkspace = async () => {
        try {
            let picked: string | null = null;
            if (window.peonyai?.selectDirectory) {
                picked = await window.peonyai.selectDirectory();
            } else {
                picked =
                    window
                        .prompt(
                            copy.settings.workspacePrompt,
                            workspaceQuery.data?.defaultFolderPath ?? "",
                        )
                        ?.trim() || null;
            }
            if (!picked) return;
            await hostClient.setDefaultWorkspace(picked);
            await queryClient.invalidateQueries({
                queryKey: ["workspace-settings"],
            });
            await queryClient.invalidateQueries({ queryKey: ["folders"] });
            showToast(copy.settings.workspaceSet(picked));
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handleClearDefaultWorkspace = async () => {
        try {
            await hostClient.setDefaultWorkspace(null);
            await queryClient.invalidateQueries({
                queryKey: ["workspace-settings"],
            });
            showToast(copy.settings.workspaceCleared);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handleInstallAgent = async (agentId: string, displayName: string) => {
        if (installingAgentId) return;
        setInstallingAgentId(agentId);
        showToast(copy.settings.installingAgent(displayName));
        try {
            const result = await hostClient.installAgent(agentId);
            await queryClient.invalidateQueries({ queryKey: ["agents"] });
            await queryClient.invalidateQueries({
                queryKey: ["agent-updates"],
            });
            showToast(
                result.success
                    ? `${displayName}：${result.message}`
                    : result.message,
            );
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        } finally {
            setInstallingAgentId(null);
        }
    };

    const handleSaveEnvPath = async (
        envId: string,
        envName: string,
        pathValue: string | null,
    ) => {
        try {
            const updated = await hostClient.setEnvironmentPath(
                envId,
                pathValue,
            );
            setEditingEnvId(null);
            setEnvPathDraft("");
            await queryClient.invalidateQueries({
                queryKey: ["runtime-environments"],
            });
            showToast(
                updated.isAvailable
                    ? copy.settings.envSaved(envName, updated.version)
                    : copy.settings.envUnavailableAfterSave(envName),
            );
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handlePickEnvPath = async (
        envId: string,
        envName: string,
        mode: "file" | "directory",
        currentPath?: string | null,
    ) => {
        try {
            let picked: string | null = null;
            if (window.peonyai?.selectPath) {
                picked = await window.peonyai.selectPath({
                    mode,
                    defaultPath: currentPath ?? undefined,
                    title:
                        mode === "file"
                            ? copy.settings.chooseEnvFile(envName)
                            : copy.settings.chooseEnvDirectory(envName),
                });
            } else if (
                mode === "directory" &&
                window.peonyai?.selectDirectory
            ) {
                picked = await window.peonyai.selectDirectory(
                    currentPath ?? undefined,
                );
            } else {
                picked =
                    window
                        .prompt(copy.settings.envPathPrompt(envName), currentPath ?? "")
                        ?.trim() || null;
            }
            if (!picked) return;
            setEnvPathDraft(picked);
            await handleSaveEnvPath(envId, envName, picked);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handleInstallEnv = async (envId: string, envName: string) => {
        if (installingEnvId) return;
        setInstallingEnvId(envId);
        showToast(copy.settings.installingEnv(envName));
        try {
            const result = await hostClient.installEnvironment(envId);
            await queryClient.invalidateQueries({
                queryKey: ["runtime-environments"],
            });
            await queryClient.invalidateQueries({ queryKey: ["agents"] });
            showToast(result.message);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        } finally {
            setInstallingEnvId(null);
        }
    };

    const handleSaveUserDefinedAgent = async () => {
        if (!editingAgent || !editingAgent.name.trim()) {
            showToast(copy.settings.agentNameRequired);
            return;
        }
        try {
            await hostClient.saveUserDefinedAgent(editingAgent);
            setEditingAgent(null);
            await queryClient.invalidateQueries({ queryKey: ["agents"] });
            showToast(t.settings.agentSaved);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        }
    };

    const handleSaveProvider = async () => {
        if (savingProvider) return;
        if (!providerName.trim() || !providerModel.trim()) {
            showToast(t.models.required);
            return;
        }
        const originalAuthenticationMethod =
            typeof editingProvider?.authenticationMethod === "number"
                ? AUTHENTICATION_METHODS[editingProvider.authenticationMethod]
                : editingProvider?.authenticationMethod;
        const tenantId =
            providerEndpointType === "Azure" &&
            (providerAuthenticationMethod === "AzureCli" ||
                providerAuthenticationMethod === "ClientSecret")
                ? providerTenantId.trim() || null
                : null;
        const clientId =
            providerEndpointType === "Azure" &&
            providerAuthenticationMethod === "ClientSecret"
                ? providerClientId.trim() || null
                : null;
        const subscriptionId =
            providerEndpointType === "Azure" &&
            providerAuthenticationMethod === "AzureCli"
                ? providerSubscriptionId.trim() || null
                : null;
        const credentialsChanged =
            editingProvider !== null &&
            (originalAuthenticationMethod !== providerAuthenticationMethod ||
                editingProvider.tenantId !== tenantId ||
                editingProvider.clientId !== clientId ||
                (editingProvider.subscriptionId ?? null) !== subscriptionId);
        const requiresSecret =
            providerAuthenticationMethod === "ApiKey" ||
            providerAuthenticationMethod === "ClientSecret";
        if (
            requiresSecret &&
            !providerSecret.trim() &&
            (!editingProvider || credentialsChanged || providerSecretPending)
        ) {
            showToast(t.models.secretRequired);
            return;
        }
        if (providerSecret.trim() && !window.peonyai?.saveSecret) {
            showToast(t.models.secureStorageRequired);
            return;
        }
        setSavingProvider(true);
        try {
            if (
                providerSecret.trim() &&
                !(await window.peonyai!.isSecureStorageAvailable())
            ) {
                throw new Error(t.models.secureStorageRequired);
            }
            const saved = await hostClient.saveModelProvider({
                id: editingProvider?.id ?? "",
                name: providerName.trim(),
                apiFormat: providerApiFormat,
                endpointType: providerEndpointType,
                authenticationMethod: providerAuthenticationMethod,
                tenantId,
                subscriptionId,
                clientId,
                baseUrl: providerBaseUrl.trim() || null,
                defaultModel: providerModel.trim(),
                enabled: editingProvider?.enabled ?? true,
            });
            setEditingProvider(saved);
            setProviderSecretPending(
                requiresSecret &&
                    (Boolean(providerSecret.trim()) ||
                        !editingProvider ||
                        credentialsChanged),
            );
            if (credentialsChanged || !requiresSecret) {
                await window.peonyai?.deleteSecret(`model:${saved.id}`);
            }
            if (!requiresSecret) {
                await hostClient.setModelSecret(saved.id, null);
            } else if (providerSecret.trim()) {
                if (
                    !(await window.peonyai!.saveSecret(
                        `model:${saved.id}`,
                        providerSecret.trim(),
                    ))
                ) {
                    throw new Error(t.models.secureStorageRequired);
                }
                await hostClient.setModelSecret(
                    saved.id,
                    providerSecret.trim(),
                );
            }
            resetProvider();
            showToast(`${t.models.saved}: ${saved.name}`);
        } catch (err) {
            showToast(err instanceof Error ? err.message : String(err));
        } finally {
            setSavingProvider(false);
            await queryClient.invalidateQueries({
                queryKey: ["model-providers"],
            });
        }
    };

    const adapters = agentsQuery.data?.adapters ?? [];
    const peonyDefinition = agentsQuery.data?.userDefinedAgents.find(
        (agent) => agent.id === "peony-agent",
    );
    const userDefinedAgents = (
        agentsQuery.data?.userDefinedAgents ?? []
    ).filter((agent) => agent.id !== "peony-agent");
    const providers = providersQuery.data ?? [];

    const renderAdapterCard = (item: (typeof adapters)[number]) => {
        const idLower = item.descriptor.id.toLowerCase();
        const canInstall = INSTALLABLE_AGENT_IDS.has(idLower);
        const isAntigravity = idLower === "antigravity";
        const isInstalling = installingAgentId === item.descriptor.id;
        const updateInfo = agentUpdatesQuery.data?.[item.descriptor.id];
        const isUpToDate =
            item.availability.isAvailable &&
            Boolean(updateInfo?.latestVersion) &&
            !updateInfo?.hasUpdate;
        const hasUpdate =
            item.availability.isAvailable && Boolean(updateInfo?.hasUpdate);

        return (
            <article key={item.descriptor.id} className="agent-card">
                <div className="agent-card-top">
                    <div className="agent-card-identity">
                        <AgentIcon
                            agentId={item.descriptor.id}
                            displayName={item.descriptor.displayName}
                            accentColor={item.descriptor.accentColor}
                        />
                        <div>
                            <h4>{item.descriptor.displayName}</h4>
                            <span>
                                {item.availability.version ??
                                    (item.descriptor.id === "peony"
                                        ? copy.settings.builtIn
                                        : copy.settings.external)}
                            </span>
                        </div>
                    </div>
                    <span
                        className={`badge ${item.availability.isAvailable ? "badge-added" : "badge-restored"}`}
                    >
                        {item.availability.isAvailable
                            ? t.common.available
                            : t.common.unavailable}
                    </span>
                </div>
                <p className="agent-card-desc">
                    {item.availability.isAvailable
                        ? item.descriptor.description
                        : item.availability.message}
                </p>
                {idLower === "peony" && peonyDefinition && (
                    <div className="agent-card-footer">
                        <span />
                        <button
                            className="btn-secondary"
                            type="button"
                            onClick={() =>
                                setEditingAgent({ ...peonyDefinition })
                            }
                        >
                            {t.common.edit}
                        </button>
                    </div>
                )}
                {canInstall && (
                    <div className="agent-card-footer">
                        <span className="path-meta">
                            {isUpToDate
                                ? copy.settings.latestInstalled(updateInfo?.latestVersion)
                                : hasUpdate
                                  ? copy.settings.updateAvailable(updateInfo?.latestVersion)
                                  : updateInfo?.latestVersion
                                    ? copy.settings.latestAvailable(updateInfo.latestVersion)
                                    : agentUpdatesQuery.isFetching
                                      ? copy.settings.checkingUpdate
                                      : isAntigravity
                                        ? copy.settings.agyInstall
                                        : copy.settings.npmInstall}
                        </span>
                        {isUpToDate ? (
                            <span className="badge badge-added">{copy.settings.upToDate}</span>
                        ) : (
                            <button
                                className={
                                    !item.availability.isAvailable || hasUpdate
                                        ? "btn-primary"
                                        : "btn-secondary"
                                }
                                type="button"
                                disabled={Boolean(installingAgentId)}
                                onClick={() =>
                                    void handleInstallAgent(
                                        item.descriptor.id,
                                        item.descriptor.displayName,
                                    )
                                }
                            >
                                {isInstalling
                                    ? copy.settings.installing
                                    : !item.availability.isAvailable
                                      ? copy.settings.installLatest
                                      : hasUpdate
                                        ? copy.settings.updateTo(updateInfo?.latestVersion)
                                        : copy.settings.updateLatest}
                            </button>
                        )}
                    </div>
                )}
            </article>
        );
    };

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
                    {settingsSection === "connection" && (
                        <>
                            <div className="page-section-head">
                                <div><h2>{t.connection.title}</h2></div>
                                {service.state !== "browser" && (
                                    <button className="btn-secondary" type="button" disabled={service.checking || service.retrying} onClick={() => service.check()}>
                                        {service.checking ? t.connection.checkInProgress : t.connection.check}
                                    </button>
                                )}
                            </div>
                            <div className="studio-group">
                                <p role="status">{t.connection[service.state]}</p>
                                {service.issue && <p>{t.connection.issues[service.issue]}</p>}
                            </div>
                        </>
                    )}
                    {settingsSection === "profile" && profileDraft && (
                        <>
                            <div className="page-section-head">
                                <div>
                                    <h2>{t.settings.navProfile}</h2>
                                    <p>
                                        {copy.settings.profileDescription}
                                    </p>
                                </div>
                            </div>

                            <div className="studio-group">
                                <div className="profile-header-left">
                                    <span className="profile-avatar-lg">
                                        {initialsOf(profileDraft.name)}
                                    </span>
                                    <div>
                                        <h4 style={{ margin: "0 0 2px" }}>
                                            {profileDraft.name}
                                        </h4>
                                        <p
                                            style={{
                                                margin: 0,
                                                fontSize: 12.5,
                                                color: "var(--text-secondary)",
                                            }}
                                        >
                                            {profileDraft.role}
                                        </p>
                                    </div>
                                </div>
                                <div className="form-grid">
                                    <div className="form-field">
                                        <label>{copy.settings.displayName}</label>
                                        <input
                                            className="form-input"
                                            value={profileDraft.name}
                                            onChange={(e) =>
                                                setProfileOverride({
                                                    ...profileDraft,
                                                    name: e.target.value,
                                                })
                                            }
                                        />
                                    </div>
                                    <div className="form-field">
                                        <label>{copy.settings.role}</label>
                                        <input
                                            className="form-input"
                                            value={profileDraft.role}
                                            onChange={(e) =>
                                                setProfileOverride({
                                                    ...profileDraft,
                                                    role: e.target.value,
                                                })
                                            }
                                        />
                                    </div>
                                </div>
                                <div className="form-field">
                                    <label>{copy.settings.tone}</label>
                                    <select
                                        className="form-select"
                                        value={profileDraft.tone}
                                        onChange={(e) =>
                                            setProfileOverride({
                                                ...profileDraft,
                                                tone: e.target.value,
                                            })
                                        }
                                    >
                                        <option value="concise">
                                            {copy.settings.concise}
                                        </option>
                                        <option value="detailed">
                                            {copy.settings.detailed}
                                        </option>
                                        <option value="formal">
                                            {copy.settings.professional}
                                        </option>
                                    </select>
                                </div>
                                <div className="form-field">
                                    <label>{copy.settings.background}</label>
                                    <textarea
                                        className="form-textarea"
                                        value={profileDraft.bio}
                                        onChange={(e) =>
                                            setProfileOverride({
                                                ...profileDraft,
                                                bio: e.target.value,
                                            })
                                        }
                                    />
                                </div>
                                <div className="profile-actions">
                                    <span className="profile-hint">
                                        {copy.settings.storedLocally}
                                    </span>
                                    <button
                                        className="btn-primary"
                                        type="button"
                                        onClick={() => void handleSaveProfile()}
                                    >
                                        {t.common.save}
                                    </button>
                                </div>
                            </div>

                            <div className="studio-group">
                                <h3 className="studio-group-title">
                                    {copy.settings.workspace}
                                </h3>
                                <p
                                    style={{
                                        margin: 0,
                                        fontSize: 13,
                                        color: "var(--text-secondary)",
                                    }}
                                >
                                    {copy.settings.workspaceDescription}
                                </p>
                                <div className="path-row">
                                    <div className="path-row-left">
                                        <span
                                            className={
                                                workspaceQuery.data
                                                    ?.defaultFolderPath
                                                    ? "path-code"
                                                    : undefined
                                            }
                                        >
                                            {workspaceQuery.data
                                                ?.defaultFolderPath ??
                                                t.settings
                                                    .defaultWorkspaceUnset}
                                        </span>
                                        <span className="path-meta">
                                            {workspaceQuery.data
                                                ?.defaultFolderName
                                                ? copy.settings.currentDirectory(workspaceQuery.data.defaultFolderName)
                                                : copy.settings.noDirectory}
                                        </span>
                                    </div>
                                    <div className="row-actions">
                                        <button
                                            className="btn-primary"
                                            type="button"
                                            onClick={() =>
                                                void handleSelectDefaultWorkspace()
                                            }
                                        >
                                            {workspaceQuery.data
                                                ?.defaultFolderPath
                                                ? copy.settings.changeDirectory
                                                : copy.common.chooseDirectory}
                                        </button>
                                        {workspaceQuery.data
                                            ?.defaultFolderPath && (
                                            <button
                                                className="btn-secondary"
                                                type="button"
                                                onClick={() =>
                                                    void handleClearDefaultWorkspace()
                                                }
                                            >
                                                {copy.settings.clear}
                                            </button>
                                        )}
                                    </div>
                                </div>
                            </div>

                            <details className="studio-group">
                                <summary
                                    className="studio-group-title"
                                    style={{ cursor: "pointer" }}
                                >
                                    {copy.settings.environments}
                                </summary>
                                <div style={{ paddingTop: 12 }}>
                                    <div style={{ display: "grid", gap: 12 }}>
                                        <div className="section-bar">
                                            <p
                                                style={{
                                                    margin: 0,
                                                    fontSize: 13,
                                                    color: "var(--text-secondary)",
                                                }}
                                            >
                                                {copy.settings.environmentsDescription}
                                            </p>
                                            <button
                                                className="btn-secondary"
                                                type="button"
                                                disabled={
                                                    environmentsQuery.isFetching
                                                }
                                                onClick={() =>
                                                    void environmentsQuery.refetch()
                                                }
                                            >
                                                {environmentsQuery.isFetching
                                                    ? copy.settings.checking
                                                    : copy.settings.detectAgain}
                                            </button>
                                        </div>

                                        {(environmentsQuery.data ?? []).map(
                                            (env) => {
                                                const isEditing =
                                                    editingEnvId === env.id;
                                                const isInstalling =
                                                    installingEnvId === env.id;
                                                return (
                                                    <div
                                                        key={env.id}
                                                        className="path-row"
                                                        style={{
                                                            flexDirection:
                                                                "column",
                                                            alignItems:
                                                                "stretch",
                                                            gap: 10,
                                                        }}
                                                    >
                                                        <div
                                                            style={{
                                                                display: "flex",
                                                                alignItems:
                                                                    "center",
                                                                justifyContent:
                                                                    "space-between",
                                                                gap: 12,
                                                            }}
                                                        >
                                                            <div className="path-row-left">
                                                                <div
                                                                    style={{
                                                                        display:
                                                                            "flex",
                                                                        alignItems:
                                                                            "center",
                                                                        gap: 8,
                                                                        flexWrap:
                                                                            "wrap",
                                                                    }}
                                                                >
                                                                    <strong
                                                                        style={{
                                                                            fontSize: 13.5,
                                                                        }}
                                                                    >
                                                                        {
                                                                            env.name
                                                                        }
                                                                    </strong>
                                                                    <span
                                                                        className={`badge ${env.isAvailable ? "badge-added" : "badge-restored"}`}
                                                                    >
                                                                        {env.isAvailable
                                                                            ? t
                                                                                  .common
                                                                                  .available
                                                                            : copy.settings.undetected}
                                                                    </span>
                                                                    {env.version && (
                                                                        <span className="path-meta">
                                                                            {
                                                                                env.version
                                                                            }
                                                                        </span>
                                                                    )}
                                                                    {env.customPath && (
                                                                        <span className="badge badge-modified">
                                                                            {copy.settings.customPath}
                                                                        </span>
                                                                    )}
                                                                </div>
                                                                <span className="path-meta">
                                                                    {
                                                                        env.description
                                                                    }
                                                                </span>
                                                                <span className="path-code">
                                                                    {env.resolvedPath ??
                                                                        env.customPath ??
                                                                        env.installHint ??
                                                                        copy.settings.missingFromPath}
                                                                </span>
                                                            </div>
                                                            <div className="row-actions">
                                                                <button
                                                                    className="btn-secondary"
                                                                    type="button"
                                                                    onClick={() => {
                                                                        if (
                                                                            isEditing
                                                                        ) {
                                                                            setEditingEnvId(
                                                                                null,
                                                                            );
                                                                            setEnvPathDraft(
                                                                                "",
                                                                            );
                                                                        } else {
                                                                            setEditingEnvId(
                                                                                env.id,
                                                                            );
                                                                            setEnvPathDraft(
                                                                                env.customPath ??
                                                                                    env.resolvedPath ??
                                                                                    "",
                                                                            );
                                                                        }
                                                                    }}
                                                                >
                                                                    {isEditing
                                                                        ? t
                                                                              .common
                                                                              .cancel
                                                                        : env.isAvailable
                                                                          ? copy.settings.changePath
                                                                          : copy.settings.setPath}
                                                                </button>
                                                                {!env.isAvailable &&
                                                                    env.canInstall && (
                                                                        <button
                                                                            className="btn-primary"
                                                                            type="button"
                                                                            disabled={Boolean(
                                                                                installingEnvId,
                                                                            )}
                                                                            onClick={() =>
                                                                                void handleInstallEnv(
                                                                                    env.id,
                                                                                    env.name,
                                                                                )
                                                                            }
                                                                        >
                                                                            {isInstalling
                                                                                ? copy.settings.installing
                                                                                : copy.settings.install}
                                                                        </button>
                                                                    )}
                                                                {!env.isAvailable &&
                                                                    !env.canInstall && (
                                                                        <button
                                                                            className="btn-secondary"
                                                                            type="button"
                                                                            onClick={() => {
                                                                                if (
                                                                                    window
                                                                                        .peonyai
                                                                                        ?.openExternal
                                                                                ) {
                                                                                    void window.peonyai.openExternal(
                                                                                        env.downloadUrl,
                                                                                    );
                                                                                } else {
                                                                                    window.open(
                                                                                        env.downloadUrl,
                                                                                        "_blank",
                                                                                        "noopener,noreferrer",
                                                                                    );
                                                                                }
                                                                            }}
                                                                        >
                                                                            {copy.settings.officialDownload}
                                                                        </button>
                                                                    )}
                                                            </div>
                                                        </div>

                                                        {isEditing && (
                                                            <div
                                                                style={{
                                                                    display:
                                                                        "flex",
                                                                    flexDirection:
                                                                        "column",
                                                                    gap: 8,
                                                                }}
                                                            >
                                                                <div
                                                                    className="path-add-bar"
                                                                    style={{
                                                                        gridTemplateColumns:
                                                                            "minmax(0, 1fr) auto auto",
                                                                    }}
                                                                >
                                                                    <input
                                                                        className="form-input"
                                                                        value={
                                                                            envPathDraft
                                                                        }
                                                                        placeholder={copy.settings.pathPlaceholder(env.name)}
                                                                        onChange={(
                                                                            e,
                                                                        ) =>
                                                                            setEnvPathDraft(
                                                                                e
                                                                                    .target
                                                                                    .value,
                                                                            )
                                                                        }
                                                                    />
                                                                    <button
                                                                        className="btn-secondary"
                                                                        type="button"
                                                                        onClick={() =>
                                                                            void handlePickEnvPath(
                                                                                env.id,
                                                                                env.name,
                                                                                "file",
                                                                                env.customPath ??
                                                                                    env.resolvedPath,
                                                                            )
                                                                        }
                                                                    >
                                                                        {copy.settings.chooseFile}
                                                                    </button>
                                                                    <button
                                                                        className="btn-secondary"
                                                                        type="button"
                                                                        onClick={() =>
                                                                            void handlePickEnvPath(
                                                                                env.id,
                                                                                env.name,
                                                                                "directory",
                                                                                env.customPath ??
                                                                                    env.resolvedPath,
                                                                            )
                                                                        }
                                                                    >
                                                                        {copy.common.chooseDirectory}
                                                                    </button>
                                                                </div>
                                                                <div
                                                                    className="row-actions"
                                                                    style={{
                                                                        justifyContent:
                                                                            "flex-end",
                                                                    }}
                                                                >
                                                                    {env.customPath && (
                                                                        <button
                                                                            className="btn-secondary"
                                                                            type="button"
                                                                            onClick={() =>
                                                                                void handleSaveEnvPath(
                                                                                    env.id,
                                                                                    env.name,
                                                                                    null,
                                                                                )
                                                                            }
                                                                        >
                                                                            {copy.settings.useAutomaticPath}
                                                                        </button>
                                                                    )}
                                                                    <button
                                                                        className="btn-primary"
                                                                        type="button"
                                                                        onClick={() =>
                                                                            void handleSaveEnvPath(
                                                                                env.id,
                                                                                env.name,
                                                                                envPathDraft.trim() ||
                                                                                    null,
                                                                            )
                                                                        }
                                                                    >
                                                                        {
                                                                            t
                                                                                .common
                                                                                .save
                                                                        }
                                                                    </button>
                                                                </div>
                                                            </div>
                                                        )}
                                                    </div>
                                                );
                                            },
                                        )}
                                    </div>
                                </div>
                            </details>
                        </>
                    )}

                    {settingsSection === "agents" &&
                        (editingAgent ? (
                            <>
                                <div className="page-section-head">
                                    <div>
                                        <h2>
                                            {editingAgent.id
                                                ? copy.settings.editAgent(editingAgent.name)
                                                : copy.settings.newAgentTitle}
                                        </h2>
                                        <p>
                                            {copy.settings.agentEditorDescription}
                                        </p>
                                    </div>
                                    <div className="row-actions">
                                        <button
                                            className="btn-secondary"
                                            type="button"
                                            onClick={() =>
                                                setEditingAgent(null)
                                            }
                                        >
                                            {copy.settings.backToList}
                                        </button>
                                        <button
                                            className="btn-primary"
                                            type="button"
                                            onClick={() =>
                                                void handleSaveUserDefinedAgent()
                                            }
                                        >
                                            {t.common.save}
                                        </button>
                                    </div>
                                </div>

                                <div className="agent-studio">
                                    <div className="studio-form">
                                        <div className="studio-group">
                                            <h3 className="studio-group-title">
                                                {copy.settings.agentIdentity}
                                            </h3>
                                            <div className="form-grid">
                                                <div className="form-field">
                                                    <label>{copy.settings.agentName}</label>
                                                    <input
                                                        className="form-input"
                                                        value={
                                                            editingAgent.name
                                                        }
                                                        placeholder={copy.settings.agentNamePlaceholder}
                                                        onChange={(e) =>
                                                            setEditingAgent({
                                                                ...editingAgent,
                                                                name: e.target
                                                                    .value,
                                                            })
                                                        }
                                                    />
                                                </div>
                                                <div className="form-field">
                                                    <label>{copy.settings.modelProvider}</label>
                                                    <select
                                                        className="form-select"
                                                        value={
                                                            editingAgent.modelProviderId ??
                                                            ""
                                                        }
                                                        onChange={(e) =>
                                                            setEditingAgent({
                                                                ...editingAgent,
                                                                modelProviderId:
                                                                    e.target
                                                                        .value ||
                                                                    null,
                                                            })
                                                        }
                                                    >
                                                        <option value="">
                                                            {copy.settings.defaultProvider}
                                                        </option>
                                                        {providers.map((p) => (
                                                            <option
                                                                key={p.id}
                                                                value={p.id}
                                                            >
                                                                {p.name} (
                                                                {p.defaultModel}
                                                                )
                                                            </option>
                                                        ))}
                                                    </select>
                                                </div>
                                            </div>
                                            <div className="form-field">
                                                <label>{copy.settings.shortDescription}</label>
                                                <input
                                                    className="form-input"
                                                    value={
                                                        editingAgent.description
                                                    }
                                                    onChange={(e) =>
                                                        setEditingAgent({
                                                            ...editingAgent,
                                                            description:
                                                                e.target.value,
                                                        })
                                                    }
                                                />
                                            </div>
                                            <div className="form-field">
                                                <label>{copy.settings.agentColor}</label>
                                                <div className="color-swatches">
                                                    {PALETTE.map((hex) => (
                                                        <button
                                                            key={hex}
                                                            type="button"
                                                            className={`color-swatch ${editingAgent.accentColor === hex ? "selected" : ""}`}
                                                            style={{
                                                                background: hex,
                                                            }}
                                                            onClick={() =>
                                                                setEditingAgent(
                                                                    {
                                                                        ...editingAgent,
                                                                        accentColor:
                                                                            hex,
                                                                    },
                                                                )
                                                            }
                                                        />
                                                    ))}
                                                </div>
                                            </div>
                                        </div>

                                        <div className="studio-group">
                                            <h3 className="studio-group-title">
                                                {copy.settings.instructions}
                                            </h3>
                                            <textarea
                                                className="form-textarea"
                                                style={{ minHeight: 120 }}
                                                value={
                                                    editingAgent.instructions
                                                }
                                                placeholder={copy.settings.instructionsPlaceholder}
                                                onChange={(e) =>
                                                    setEditingAgent({
                                                        ...editingAgent,
                                                        instructions:
                                                            e.target.value,
                                                    })
                                                }
                                            />
                                        </div>
                                    </div>

                                    <aside className="studio-preview">
                                        <span className="preview-label">
                                            {copy.settings.livePreview}
                                        </span>
                                        <div className="preview-hero">
                                            <span
                                                className="agent-badge-avatar"
                                                style={{
                                                    background:
                                                        editingAgent.accentColor,
                                                }}
                                            >
                                                {initialsOf(
                                                    editingAgent.name || copy.settings.unnamedAgent,
                                                )}
                                            </span>
                                            <div>
                                                <h4
                                                    style={{
                                                        margin: "0 0 2px",
                                                    }}
                                                >
                                                    {editingAgent.name ||
                                                        copy.settings.unnamedAgent}
                                                </h4>
                                                <span
                                                    style={{
                                                        fontSize: 12,
                                                        color: "var(--text-muted)",
                                                    }}
                                                >
                                                    Peony AI
                                                </span>
                                            </div>
                                        </div>
                                        <p className="agent-card-desc">
                                            {editingAgent.description ||
                                                copy.settings.noAgentDescription}
                                        </p>
                                        <div className="preview-bubble">
                                            {editingAgent.instructions ||
                                                copy.settings.noAgentInstructions}
                                        </div>
                                    </aside>
                                </div>
                            </>
                        ) : (
                            <>
                                <div className="page-section-head">
                                    <div>
                                        <h2>{t.settings.navAgents}</h2>
                                        <p>
                                            {copy.settings.agentsDescription}
                                        </p>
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
                                        {copy.common.newAgent}
                                    </button>
                                </div>

                                {userDefinedAgents.length > 0 && (
                                    <>
                                        <div className="section-bar">
                                            <h3>
                                                {copy.settings.customAgents(userDefinedAgents.length)}
                                            </h3>
                                        </div>
                                        <div className="agent-card-grid">
                                            {userDefinedAgents.map((a) => (
                                                <article
                                                    key={a.id}
                                                    className="agent-card"
                                                >
                                                    <div className="agent-card-top">
                                                        <div className="agent-card-identity">
                                                            <span
                                                                className="agent-badge-avatar"
                                                                style={{
                                                                    background:
                                                                        a.accentColor,
                                                                }}
                                                            >
                                                                {initialsOf(
                                                                    a.name,
                                                                )}
                                                            </span>
                                                            <div>
                                                                <h4>
                                                                    {a.name}
                                                                </h4>
                                                                <span>
                                                                    {a.modelId ??
                                                                        copy.settings.defaultModel}
                                                                </span>
                                                            </div>
                                                        </div>
                                                        <span className="badge badge-added">
                                                            {copy.settings.custom}
                                                        </span>
                                                    </div>
                                                    <p className="agent-card-desc">
                                                        {a.description}
                                                    </p>
                                                    <div className="agent-card-footer">
                                                        <span />
                                                        <div className="row-actions">
                                                            <button
                                                                className="btn-secondary"
                                                                type="button"
                                                                onClick={() =>
                                                                    setEditingAgent(
                                                                        {
                                                                            ...a,
                                                                        },
                                                                    )
                                                                }
                                                            >
                                                                {t.common.edit}
                                                            </button>
                                                            <button
                                                                className="btn-ghost-danger"
                                                                type="button"
                                                                onClick={async () => {
                                                                    await hostClient.deleteUserDefinedAgent(
                                                                        a.id,
                                                                    );
                                                                    await queryClient.invalidateQueries(
                                                                        {
                                                                            queryKey:
                                                                                [
                                                                                    "agents",
                                                                                ],
                                                                        },
                                                                    );
                                                                    showToast(
                                                                        copy.settings.agentRemoved(a.name),
                                                                    );
                                                                }}
                                                            >
                                                                {
                                                                    t.common
                                                                        .delete
                                                                }
                                                            </button>
                                                        </div>
                                                    </div>
                                                </article>
                                            ))}
                                        </div>
                                    </>
                                )}

                                <div className="section-bar">
                                    <h3>{copy.settings.localAgents}</h3>
                                </div>
                                <div className="agent-card-grid">
                                    {adapters.map(renderAdapterCard)}
                                </div>
                            </>
                        ))}

                    {settingsSection === "models" && (
                        <>
                            <div className="page-section-head">
                                <div>
                                    <h2>{t.settings.navModels}</h2>
                                </div>
                                {!creatingProvider && (
                                    <button
                                        className="btn-primary"
                                        type="button"
                                        onClick={() => {
                                            resetProvider();
                                            setCreatingProvider(true);
                                        }}
                                    >
                                        + {t.models.add}
                                    </button>
                                )}
                            </div>

                            {creatingProvider && (
                                <div className="studio-group">
                                    <div className="section-bar">
                                        <h3 className="studio-group-title">
                                            {editingProvider
                                                ? t.models.edit
                                                : t.models.add}
                                        </h3>
                                        <button
                                            className="btn-secondary"
                                            type="button"
                                            disabled={savingProvider}
                                            onClick={resetProvider}
                                        >
                                            {t.common.cancel}
                                        </button>
                                    </div>
                                    <div className="form-grid">
                                        <div className="form-field">
                                            <label htmlFor="provider-name">
                                                {t.models.name}
                                            </label>
                                            <input
                                                id="provider-name"
                                                className="form-input"
                                                value={providerName}
                                                disabled={savingProvider}
                                                onChange={(e) =>
                                                    setProviderName(
                                                        e.target.value,
                                                    )
                                                }
                                            />
                                        </div>
                                        <div className="form-field">
                                            <label htmlFor="provider-type">
                                                {t.models.protocol}
                                            </label>
                                            <select
                                                id="provider-type"
                                                disabled={savingProvider}
                                                className="form-select"
                                                value={providerApiFormat}
                                                onChange={(e) => {
                                                    const format = e.target
                                                        .value as ModelApiFormat;
                                                    setProviderApiFormat(
                                                        format,
                                                    );
                                                    if (
                                                        format ===
                                                            "GeminiGenerateContent" &&
                                                        providerAuthenticationMethod ===
                                                            "None"
                                                    )
                                                        setProviderAuthenticationMethod(
                                                            "ApiKey",
                                                        );
                                                }}
                                            >
                                                {ENDPOINT_FORMATS[
                                                    providerEndpointType
                                                ].map((format) => (
                                                    <option
                                                        key={format}
                                                        value={format}
                                                    >
                                                        {format}
                                                    </option>
                                                ))}
                                            </select>
                                        </div>
                                        <div className="form-field">
                                            <label htmlFor="provider-service">
                                                {t.models.serviceType}
                                            </label>
                                            <select
                                                id="provider-service"
                                                className="form-select"
                                                disabled={savingProvider}
                                                value={providerEndpointType}
                                                onChange={(event) => {
                                                    const endpoint = event
                                                        .target
                                                        .value as ModelEndpointType;
                                                    setProviderEndpointType(
                                                        endpoint,
                                                    );
                                                    if (
                                                        !ENDPOINT_FORMATS[
                                                            endpoint
                                                        ].includes(
                                                            providerApiFormat,
                                                        )
                                                    )
                                                        setProviderApiFormat(
                                                            ENDPOINT_FORMATS[
                                                                endpoint
                                                            ][0],
                                                        );
                                                    if (
                                                        endpoint === "Azure" &&
                                                        !editingProvider
                                                    ) {
                                                        setProviderAuthenticationMethod(
                                                            "DefaultAzureCredential",
                                                        );
                                                        setProviderSecret("");
                                                        setProviderTenantId("");
                                                        setProviderSubscriptionId("");
                                                        setProviderClientId("");
                                                    } else if (
                                                        (endpoint !== "Azure" &&
                                                            (providerAuthenticationMethod ===
                                                                "AzureCli" ||
                                                                providerAuthenticationMethod ===
                                                                    "ClientSecret" ||
                                                                providerAuthenticationMethod ===
                                                                    "DefaultAzureCredential")) ||
                                                        (endpoint !== "Custom" &&
                                                            providerAuthenticationMethod ===
                                                                "None")
                                                    )
                                                        setProviderAuthenticationMethod(
                                                            "ApiKey",
                                                        );
                                                }}
                                            >
                                                <option value="Custom">
                                                    {t.models.compatible}
                                                </option>
                                                <option value="OpenAI">
                                                    OpenAI
                                                </option>
                                                <option value="Anthropic">
                                                    Anthropic
                                                </option>
                                                <option value="Google">
                                                    Google
                                                </option>
                                                <option value="Azure">
                                                    Azure
                                                </option>
                                            </select>
                                        </div>
                                        <div className="form-field">
                                            <label htmlFor="provider-model">
                                                {providerEndpointType ===
                                                "Azure"
                                                    ? t.models.deployment
                                                    : t.models.model}
                                            </label>
                                            <input
                                                id="provider-model"
                                                disabled={savingProvider}
                                                className="form-input"
                                                value={providerModel}
                                                onChange={(e) =>
                                                    setProviderModel(
                                                        e.target.value,
                                                    )
                                                }
                                            />
                                        </div>
                                        <div className="form-field">
                                            <label htmlFor="provider-endpoint">
                                                {providerEndpointType ===
                                                    "Azure" ||
                                                providerEndpointType ===
                                                    "Custom"
                                                    ? t.models.endpoint
                                                    : t.models.optionalEndpoint}
                                            </label>
                                            <input
                                                id="provider-endpoint"
                                                disabled={savingProvider}
                                                className="form-input"
                                                value={providerBaseUrl}
                                                placeholder={
                                                    providerEndpointType ===
                                                    "Azure"
                                                        ? "https://resource.openai.azure.com"
                                                        : "http://127.0.0.1:11434/v1"
                                                }
                                                onChange={(e) =>
                                                    setProviderBaseUrl(
                                                        e.target.value,
                                                    )
                                                }
                                            />
                                        </div>
                                    </div>
                                    {
                                        <div className="form-grid">
                                            <div className="form-field">
                                                <label htmlFor="provider-authentication">
                                                    {t.models.authentication}
                                                </label>
                                                <select
                                                    id="provider-authentication"
                                                    className="form-select"
                                                    value={
                                                        providerAuthenticationMethod
                                                    }
                                                    disabled={savingProvider}
                                                    onChange={(event) => {
                                                        setProviderAuthenticationMethod(
                                                            event.target
                                                                .value as ModelAuthenticationMethod,
                                                        );
                                                        setProviderSecret("");
                                                        setProviderTenantId("");
                                                        setProviderSubscriptionId(
                                                            "",
                                                        );
                                                        setProviderClientId("");
                                                    }}
                                                >
                                                    {providerEndpointType === "Azure" && (
                                                        <option value="DefaultAzureCredential">
                                                            {t.models.defaultAzureCredential}
                                                        </option>
                                                    )}
                                                    <option value="ApiKey">
                                                        {t.models.apiKey}
                                                    </option>
                                                    {providerEndpointType ===
                                                        "Azure" && (
                                                        <option value="AzureCli">
                                                            {t.models.azureCli}
                                                        </option>
                                                    )}
                                                    {providerEndpointType ===
                                                        "Azure" && (
                                                        <option value="ClientSecret">
                                                            {
                                                                t.models
                                                                    .clientSecretAuth
                                                            }
                                                        </option>
                                                    )}
                                                    {providerEndpointType ===
                                                        "Custom" &&
                                                        providerApiFormat !==
                                                            "GeminiGenerateContent" && (
                                                            <option value="None">
                                                                {
                                                                    t.models
                                                                        .noAuthentication
                                                                }
                                                            </option>
                                                        )}
                                                </select>
                                            </div>
                                            {providerEndpointType === "Azure" &&
                                                (providerAuthenticationMethod === "AzureCli" ||
                                                    providerAuthenticationMethod === "ClientSecret") && (
                                                    <div className="form-field">
                                                        <label htmlFor="provider-tenant">
                                                            {providerAuthenticationMethod ===
                                                            "AzureCli"
                                                                ? t.models
                                                                      .optionalTenant
                                                                : t.models
                                                                      .tenant}
                                                        </label>
                                                        <input
                                                            id="provider-tenant"
                                                            className="form-input"
                                                            value={
                                                                providerTenantId
                                                            }
                                                            disabled={
                                                                savingProvider
                                                            }
                                                            onChange={(event) =>
                                                                setProviderTenantId(
                                                                    event.target
                                                                        .value,
                                                                )
                                                            }
                                                        />
                                                    </div>
                                                )}
                                            {providerAuthenticationMethod ===
                                                "AzureCli" && (
                                                <div className="form-field">
                                                    <label htmlFor="provider-subscription">
                                                        {
                                                            t.models
                                                                .optionalSubscription
                                                        }
                                                    </label>
                                                    <input
                                                        id="provider-subscription"
                                                        className="form-input"
                                                        value={
                                                            providerSubscriptionId
                                                        }
                                                        disabled={
                                                            savingProvider
                                                        }
                                                        onChange={(event) =>
                                                            setProviderSubscriptionId(
                                                                event.target
                                                                    .value,
                                                            )
                                                        }
                                                    />
                                                </div>
                                            )}
                                            {providerAuthenticationMethod ===
                                                "ClientSecret" && (
                                                <div className="form-field">
                                                    <label htmlFor="provider-client">
                                                        {t.models.client}
                                                    </label>
                                                    <input
                                                        id="provider-client"
                                                        className="form-input"
                                                        value={providerClientId}
                                                        disabled={
                                                            savingProvider
                                                        }
                                                        onChange={(event) =>
                                                            setProviderClientId(
                                                                event.target
                                                                    .value,
                                                            )
                                                        }
                                                    />
                                                </div>
                                            )}
                                        </div>
                                    }
                                    {(providerAuthenticationMethod ===
                                        "ApiKey" ||
                                        providerAuthenticationMethod ===
                                            "ClientSecret") && (
                                        <div className="form-field">
                                            <label htmlFor="provider-secret">
                                                {providerAuthenticationMethod ===
                                                "ClientSecret"
                                                    ? t.models.clientSecret
                                                    : t.models.apiKey}
                                            </label>
                                            <input
                                                id="provider-secret"
                                                autoComplete="off"
                                                disabled={savingProvider}
                                                className="form-input"
                                                type="password"
                                                value={providerSecret}
                                                onChange={(e) =>
                                                    setProviderSecret(
                                                        e.target.value,
                                                    )
                                                }
                                            />
                                        </div>
                                    )}
                                    <div className="profile-actions">
                                        <button
                                            disabled={savingProvider}
                                            className="btn-primary"
                                            type="button"
                                            onClick={() =>
                                                void handleSaveProvider()
                                            }
                                        >
                                            {t.common.save}
                                        </button>
                                    </div>
                                </div>
                            )}

                            {creatingProvider ? null : providers.length ===
                              0 ? (
                                <div className="empty-drawer">
                                    {t.models.empty}
                                </div>
                            ) : (
                                providers.map((p) => (
                                    <div key={p.id} className="pref-row">
                                        <div>
                                            <h4>
                                                {p.name} · {p.defaultModel}
                                            </h4>
                                            <p>
                                                {typeof p.apiFormat === "number"
                                                    ? API_FORMATS[p.apiFormat]
                                                    : p.apiFormat}
                                                {` · ${typeof p.endpointType === "number" ? ENDPOINT_TYPES[p.endpointType] : p.endpointType}`}
                                                {` · ${typeof p.authenticationMethod === "number" ? AUTHENTICATION_METHODS[p.authenticationMethod] : p.authenticationMethod}`}
                                                {p.baseUrl
                                                    ? ` · ${p.baseUrl}`
                                                    : ""}
                                            </p>
                                        </div>
                                        <div className="row-actions">
                                            <button
                                                className="btn-secondary"
                                                type="button"
                                                disabled={
                                                    savingProvider ||
                                                    testingProviderId !== null
                                                }
                                                onClick={() => editProvider(p)}
                                            >
                                                {t.common.edit}
                                            </button>
                                            <button
                                                disabled={
                                                    testingProviderId !==
                                                        null || savingProvider
                                                }
                                                aria-busy={testingProviderId === p.id}
                                                className="btn-secondary"
                                                type="button"
                                                onClick={async () => {
                                                    setTestingProviderId(p.id);
                                                    try {
                                                        const res =
                                                            await hostClient.testModelProvider(
                                                                p.id,
                                                            );
                                                            const messages = resources[useAppStore.getState().locale].models;
                                                            showToast(res.success
                                                                ? `${messages.testSuccess}: ${res.message}`
                                                                : `${messages.testFailure}: ${connectionTestFailureDetail(messages.testFailureDetails, res.errorCode)}`);
                                                    } catch (error) {
                                                        showToast(
                                                            error instanceof
                                                                Error
                                                                ? error.message
                                                                : String(error),
                                                        );
                                                    } finally {
                                                        setTestingProviderId(
                                                            null,
                                                        );
                                                    }
                                                }}
                                            >
                                                {testingProviderId === p.id ? (
                                                    <LoaderCircle aria-hidden="true" className="size-3.5 shrink-0 motion-safe:animate-spin" />
                                                ) : (
                                                    <Plug aria-hidden="true" className="size-3.5 shrink-0" />
                                                )}
                                                {t.common.test}
                                            </button>
                                            <button
                                                disabled={
                                                    savingProvider ||
                                                    testingProviderId !== null
                                                }
                                                className="btn-ghost-danger"
                                                type="button"
                                                onClick={async () => {
                                                    await hostClient.deleteModelProvider(
                                                        p.id,
                                                    );
                                                    if (
                                                        window.peonyai
                                                            ?.deleteSecret
                                                    ) {
                                                        await window.peonyai.deleteSecret(
                                                            `model:${p.id}`,
                                                        );
                                                    }
                                                    await queryClient.invalidateQueries(
                                                        {
                                                            queryKey: [
                                                                "model-providers",
                                                            ],
                                                        },
                                                    );
                                                    if (
                                                        editingProvider?.id ===
                                                        p.id
                                                    )
                                                        resetProvider();
                                                    showToast(
                                                        `${t.models.removed}: ${p.name}`,
                                                    );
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
                                    <p>
                                        {copy.settings.safetyDescription}
                                    </p>
                                </div>
                            </div>
                            <div className="pref-row">
                                <div>
                                    <h4>{copy.settings.folderAccess}</h4>
                                    <p>
                                        {copy.settings.folderAccessDescription}
                                    </p>
                                </div>
                                <span className="badge badge-added">
                                    {t.common.enabled}
                                </span>
                            </div>
                            <div className="pref-row">
                                <div>
                                    <h4>{copy.settings.backups}</h4>
                                    <p>
                                        {copy.settings.backupsDescription}
                                    </p>
                                </div>
                                <span className="badge badge-added">
                                    {t.common.enabled}
                                </span>
                            </div>
                        </>
                    )}
                </div>
            </div>
        </section>
    );
}
