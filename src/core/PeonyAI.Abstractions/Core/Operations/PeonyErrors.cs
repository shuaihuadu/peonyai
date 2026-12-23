// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>定义 Peony AI 自有应用错误。</summary>
public static class PeonyErrors
{
    /// <summary>获取提示词缺失错误。</summary>
    public static ErrorDescriptor PromptRequired { get; } = new("task.prompt_required", ErrorKind.InvalidRequest);

    /// <summary>获取对话标题为空或超过允许长度的错误。</summary>
    public static ErrorDescriptor InvalidTaskTitle { get; } = new("task.invalid_title", ErrorKind.InvalidRequest);

    /// <summary>获取对话未停止、不能删除的错误。</summary>
    public static ErrorDescriptor TaskDeleteUnavailable { get; } = new("task.delete_unavailable", ErrorKind.Conflict);

    /// <summary>获取当前请求需要绑定目录的错误。</summary>
    public static ErrorDescriptor TaskWorkspaceRequired { get; } = new("task.workspace_required", ErrorKind.InvalidRequest);

    /// <summary>获取当前智能体不支持更换工作文件夹的错误。</summary>
    public static ErrorDescriptor TaskWorkspaceFixed { get; } = new("task.workspace_fixed", ErrorKind.Conflict);

    /// <summary>获取发送时目录选择已变化的错误。</summary>
    public static ErrorDescriptor TaskWorkspaceChanged { get; } = new("task.workspace_changed", ErrorKind.Conflict);

    /// <summary>获取当前回复不可重新生成的错误。</summary>
    public static ErrorDescriptor TaskReplyUnavailable { get; } = new("task.reply_unavailable", ErrorKind.Conflict);

    /// <summary>获取无效的回复反馈错误。</summary>
    public static ErrorDescriptor InvalidTaskReplyFeedback { get; } = new("task.invalid_reply_feedback", ErrorKind.InvalidRequest);

    /// <summary>获取智能体名称缺失错误。</summary>
    public static ErrorDescriptor AgentNameRequired { get; } = new("agent.name_required", ErrorKind.InvalidRequest);

    /// <summary>获取目录路径缺失错误。</summary>
    public static ErrorDescriptor FolderPathRequired { get; } = new("folder.path_required", ErrorKind.InvalidRequest);

    /// <summary>获取目标目录不存在错误。</summary>
    public static ErrorDescriptor DirectoryNotFound { get; } = new("folder.directory_not_found", ErrorKind.InvalidRequest);

    /// <summary>获取已注册目录不存在错误。</summary>
    public static ErrorDescriptor FolderNotFound { get; } = new("folder.not_found", ErrorKind.NotFound);

    /// <summary>获取技能路径缺失错误。</summary>
    public static ErrorDescriptor SkillPathRequired { get; } = new("skill.path_required", ErrorKind.InvalidRequest);

    /// <summary>获取不支持的模型提供方或认证方式错误。</summary>
    public static ErrorDescriptor UnsupportedModelProvider { get; } = new("model.unsupported_provider", ErrorKind.InvalidRequest);

    /// <summary>获取模型提供方不支持 Entra 认证错误。</summary>
    public static ErrorDescriptor UnsupportedEntraAuthentication { get; } = new("model.entra_requires_azure_openai", ErrorKind.InvalidRequest);

    /// <summary>获取无效的 Azure OpenAI 终结点错误。</summary>
    public static ErrorDescriptor InvalidAzureEndpoint { get; } = new("model.invalid_azure_endpoint", ErrorKind.InvalidRequest);

    /// <summary>获取 Azure OpenAI 部署名称缺失错误。</summary>
    public static ErrorDescriptor DeploymentRequired { get; } = new("model.deployment_required", ErrorKind.InvalidRequest);

    /// <summary>获取租户或客户端标识无效错误。</summary>
    public static ErrorDescriptor InvalidClientIdentity { get; } = new("model.invalid_client_identity", ErrorKind.InvalidRequest);

    /// <summary>获取 Azure CLI 租户标识无效错误。</summary>
    public static ErrorDescriptor InvalidTenantId { get; } = new("model.invalid_tenant_id", ErrorKind.InvalidRequest);

    /// <summary>获取 Azure CLI 订阅标识无效或不适用错误。</summary>
    public static ErrorDescriptor InvalidSubscriptionId { get; } = new("model.invalid_subscription_id", ErrorKind.InvalidRequest);

    /// <summary>获取不支持的调度时区错误。</summary>
    public static ErrorDescriptor UnsupportedTimeZone { get; } = new("schedule.unsupported_time_zone", ErrorKind.InvalidRequest);

    /// <summary>获取定时触发器配置无效错误。</summary>
    public static ErrorDescriptor InvalidScheduleTrigger { get; } = new("schedule.invalid_trigger", ErrorKind.InvalidRequest);

    /// <summary>获取意外内部错误。</summary>
    public static ErrorDescriptor InternalError { get; } = new("common.internal_error", ErrorKind.Internal);
}
