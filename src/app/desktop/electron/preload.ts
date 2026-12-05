import { contextBridge, ipcRenderer } from "electron";
import type { PeonyAIDesktopApi } from "../src/shared/network/contracts.js";

const api: PeonyAIDesktopApi = {
    platform: process.platform,
    getAppMetadata: () => ipcRenderer.invoke("peonyai:app-metadata"),
    getConnectionState: () => ipcRenderer.invoke("peonyai:connection-state"),
    onConnectionStateChanged: (listener) => {
        const handler = (
            _event: Electron.IpcRendererEvent,
            snapshot: Parameters<typeof listener>[0],
        ): void => {
            listener(snapshot);
        };
        ipcRenderer.on("peonyai:connection-state-changed", handler);
        return () =>
            ipcRenderer.removeListener(
                "peonyai:connection-state-changed",
                handler,
            );
    },
    onGlobalApiError: (listener) => {
        const handler = (
            _event: Electron.IpcRendererEvent,
            error: Parameters<typeof listener>[0],
        ): void => {
            listener(error);
        };
        ipcRenderer.on("peonyai:global-api-error", handler);
        return () =>
            ipcRenderer.removeListener("peonyai:global-api-error", handler);
    },
    restoreAuth: () => ipcRenderer.invoke("peonyai:restore-auth"),
    login: (request) => ipcRenderer.invoke("peonyai:login", request),
    unlock: (password) => ipcRenderer.invoke("peonyai:unlock", password),
    changePassword: (request) =>
        ipcRenderer.invoke("peonyai:change-password", request),
    logout: () => ipcRenderer.invoke("peonyai:logout"),
    reportActivity: () => ipcRenderer.send("peonyai:activity"),
    onAuthStateChanged: (listener) => {
        const handler = (
            _event: Electron.IpcRendererEvent,
            snapshot: Parameters<typeof listener>[0],
        ): void => {
            listener(snapshot);
        };
        ipcRenderer.on("peonyai:auth-state-changed", handler);
        return () =>
            ipcRenderer.removeListener("peonyai:auth-state-changed", handler);
    },
    listMyAgents: () => ipcRenderer.invoke("peonyai:list-my-agents"),
    listSharedAgents: () => ipcRenderer.invoke("peonyai:list-shared-agents"),
    deleteAgent: (agentId) =>
        ipcRenderer.invoke("peonyai:delete-agent", agentId),
    shareAgent: (agentId) => ipcRenderer.invoke("peonyai:share-agent", agentId),
    unshareAgent: (agentId) =>
        ipcRenderer.invoke("peonyai:unshare-agent", agentId),
    revokeAgentShare: (agentId) =>
        ipcRenderer.invoke("peonyai:revoke-agent-share", agentId),
    listTools: () => ipcRenderer.invoke("peonyai:list-tools"),
    listSkills: () => ipcRenderer.invoke("peonyai:list-skills"),
    uploadSkill: (file) => ipcRenderer.invoke("peonyai:upload-skill", file),
    updateSkill: (skillId, request) =>
        ipcRenderer.invoke("peonyai:update-skill", skillId, request),
    deleteSkill: (skillId) =>
        ipcRenderer.invoke("peonyai:delete-skill", skillId),
    listModels: () => ipcRenderer.invoke("peonyai:list-models"),
    getModelManagementInfo: () =>
        ipcRenderer.invoke("peonyai:model-management-info"),
    testModel: (modelId) => ipcRenderer.invoke("peonyai:test-model", modelId),
    openExternal: (url) => ipcRenderer.invoke("peonyai:open-external", url),
    listAccounts: () => ipcRenderer.invoke("peonyai:list-accounts"),
    createAccount: (request) =>
        ipcRenderer.invoke("peonyai:create-account", request),
    unlockAccount: (userId) =>
        ipcRenderer.invoke("peonyai:unlock-account", userId),
    disableAccount: (userId) =>
        ipcRenderer.invoke("peonyai:disable-account", userId),
    enableAccount: (userId) =>
        ipcRenderer.invoke("peonyai:enable-account", userId),
    resetAccountPassword: (userId) =>
        ipcRenderer.invoke("peonyai:reset-account-password", userId),
    getAgent: (agentId) => ipcRenderer.invoke("peonyai:get-agent", agentId),
    createAgent: (request) =>
        ipcRenderer.invoke("peonyai:create-agent", request),
    updateAgent: (agentId, request) =>
        ipcRenderer.invoke("peonyai:update-agent", agentId, request),
    cloneAgent: (agentId) => ipcRenderer.invoke("peonyai:clone-agent", agentId),
    uploadAgentAvatar: (file) =>
        ipcRenderer.invoke("peonyai:upload-agent-avatar", file),
    listKnowledgeBases: () =>
        ipcRenderer.invoke("peonyai:list-knowledge-bases"),
    getKnowledgeBase: (knowledgeBaseId) =>
        ipcRenderer.invoke("peonyai:get-knowledge-base", knowledgeBaseId),
    createKnowledgeBase: (request) =>
        ipcRenderer.invoke("peonyai:create-knowledge-base", request),
    updateKnowledgeBase: (knowledgeBaseId, request) =>
        ipcRenderer.invoke(
            "peonyai:update-knowledge-base",
            knowledgeBaseId,
            request,
        ),
    deleteKnowledgeBase: (knowledgeBaseId) =>
        ipcRenderer.invoke("peonyai:delete-knowledge-base", knowledgeBaseId),
    listKnowledgeBaseDocuments: (knowledgeBaseId) =>
        ipcRenderer.invoke(
            "peonyai:list-knowledge-base-documents",
            knowledgeBaseId,
        ),
    uploadKnowledgeBaseDocument: (knowledgeBaseId, file) =>
        ipcRenderer.invoke(
            "peonyai:upload-knowledge-base-document",
            knowledgeBaseId,
            file,
        ),
    deleteKnowledgeBaseDocument: (knowledgeBaseId, documentId) =>
        ipcRenderer.invoke(
            "peonyai:delete-knowledge-base-document",
            knowledgeBaseId,
            documentId,
        ),
    publishAgent: (agentId, changeSummary) =>
        ipcRenderer.invoke("peonyai:publish-agent", agentId, changeSummary),
    listAgentVersions: (agentId) =>
        ipcRenderer.invoke("peonyai:list-agent-versions", agentId),
    rollbackAgentVersion: (agentId, versionId, changeSummary) =>
        ipcRenderer.invoke(
            "peonyai:rollback-agent-version",
            agentId,
            versionId,
            changeSummary,
        ),
    createAgentConversation: (agentId) =>
        ipcRenderer.invoke("peonyai:create-agent-conversation", agentId),
    listAgentConversations: (agentId) =>
        ipcRenderer.invoke("peonyai:list-agent-conversations", agentId),
    getAgentConversationMessages: (agentId, conversationId) =>
        ipcRenderer.invoke(
            "peonyai:get-agent-conversation-messages",
            agentId,
            conversationId,
        ),
    deleteAgentConversationMessage: (agentId, conversationId, messageId) =>
        ipcRenderer.invoke(
            "peonyai:delete-agent-conversation-message",
            agentId,
            conversationId,
            messageId,
        ),
    clearAgentConversation: (agentId, conversationId) =>
        ipcRenderer.invoke(
            "peonyai:clear-agent-conversation",
            agentId,
            conversationId,
        ),
    deleteAgentConversation: (agentId, conversationId) =>
        ipcRenderer.invoke(
            "peonyai:delete-agent-conversation",
            agentId,
            conversationId,
        ),
    chat: (request) => ipcRenderer.invoke("peonyai:chat", request),
    getChatRun: (requestId) =>
        ipcRenderer.invoke("peonyai:get-chat-run", requestId),
    getActiveAgentChatRun: (agentId) =>
        ipcRenderer.invoke("peonyai:get-active-agent-chat-run", agentId),
    stopChat: (requestId) => ipcRenderer.invoke("peonyai:stop-chat", requestId),
    onChatRunChanged: (listener) => {
        const handler = (
            _event: Electron.IpcRendererEvent,
            snapshot: Parameters<typeof listener>[0],
        ): void => {
            listener(snapshot);
        };
        ipcRenderer.on("peonyai:chat-run-changed", handler);
        return () =>
            ipcRenderer.removeListener("peonyai:chat-run-changed", handler);
    },
};

contextBridge.exposeInMainWorld("peonyai", api);
