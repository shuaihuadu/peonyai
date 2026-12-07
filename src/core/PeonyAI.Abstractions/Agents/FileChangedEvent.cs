// Copyright (c) ShuaiHua Du. All rights reserved.

using PeonyAI.Abstractions.Folders;

namespace PeonyAI.Abstractions.Agents;

/// <summary>
/// 表示文件夹中发生了文件新增、修改或删除的事件。
/// </summary>
/// <param name="Change">获取文件变更记录。</param>
public sealed record FileChangedEvent(FileChangeRecord Change) : AgentRunEvent;
