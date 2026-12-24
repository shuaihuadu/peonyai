// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 表示一次执行中的待办条目。
/// </summary>
/// <param name="Content">对用户可见的工作内容。</param>
/// <param name="Status">条目状态：pending、in_progress 或 completed。</param>
public sealed record RunTodoItem(string Content, string Status);
