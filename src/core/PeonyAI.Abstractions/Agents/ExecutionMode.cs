// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 表示任务的协作与文件修改权限模式。
/// </summary>
public enum ExecutionMode
{
    /// <summary>
    /// 仅分析建议，不修改任何文件。
    /// </summary>
    PlanOnly = 0,

    /// <summary>
    /// 修改文件或执行脚本前向用户确认。
    /// </summary>
    AskBeforeEdit = 1,

    /// <summary>
    /// 在绑定文件夹内直接代办并保留备份。
    /// </summary>
    AutoHandle = 2,
}
