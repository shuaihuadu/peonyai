// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Storage;

/// <summary>工作空间应用服务使用的统一持久化组合契约；细粒度消费者优先依赖单一领域仓储接口。</summary>
public interface IWorkspaceStore :
    IProfileRepository,
    IModelProviderRepository,
    ICustomAgentRepository,
    IFolderRepository,
    ITaskRepository,
    ITaskEventStore,
    IFileChangeRepository,
    ISkillPathRepository,
    IMcpServerRepository,
    IScheduleRepository,
    IAppSettingsStore
{
    /// <summary>获取数据库路径。</summary>
    string DatabasePath { get; }
}
