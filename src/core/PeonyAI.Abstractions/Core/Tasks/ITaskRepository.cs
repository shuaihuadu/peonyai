// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>任务记录仓储契约。</summary>
public interface ITaskRepository
{
    /// <summary>列出所有任务记录。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>任务列表。</returns>
    Task<IReadOnlyList<TaskRecord>> ListTasksAsync(CancellationToken cancellationToken = default);

    /// <summary>置顶任务优先，其余按更新时间和标识降序读取指定页。</summary>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页记录数。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>分页结果。</returns>
    Task<PagedResult<TaskRecord>> ListTaskPageAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>按标识查询单个任务记录。</summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>找到的任务记录，不存在时返回 <see langword="null"/>。</returns>
    Task<TaskRecord?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 将任务移到置顶队列最前或取消置顶。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="pinned">为真时置顶，为假时取消置顶。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>找到并更新任务时为真。</returns>
    Task<bool> SetTaskPinnedAsync(Guid taskId, bool pinned, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新任务标题，不改变最后活动时间。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="title">新标题。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>找到并更新任务时为真。</returns>
    Task<bool> RenameTaskAsync(Guid taskId, string title, CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除任务主记录及数据库中关联的对话记录。
    /// </summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>找到并删除任务时为真。</returns>
    Task<bool> DeleteTaskAsync(Guid taskId, CancellationToken cancellationToken = default);

    /// <summary>创建新任务记录。</summary>
    /// <param name="folderId">所属文件夹标识。</param>
    /// <param name="title">任务标题。</param>
    /// <param name="agentId">目标智能体标识。</param>
    /// <param name="executionMode">执行模式。</param>
    /// <param name="status">初始状态。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>创建后的任务记录。</returns>
    Task<TaskRecord> CreateTaskAsync(Guid? folderId, string title, string agentId, AgentExecutionMode executionMode, string status, CancellationToken cancellationToken = default);

    /// <summary>更新任务状态与可选外部会话标识。</summary>
    /// <param name="taskId">任务标识。</param>
    /// <param name="status">目标状态。</param>
    /// <param name="externalSessionId">可选外部会话标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    Task UpdateTaskStateAsync(Guid taskId, string status, string? externalSessionId = null, CancellationToken cancellationToken = default);
}
