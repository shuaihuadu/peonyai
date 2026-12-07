// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 表示恢复任务文件改动的请求体。
/// </summary>
/// <param name="ChangeId">获取可选单条变更标识；为空时恢复本次任务的全部改动。</param>
public sealed record RestoreTaskChangesRequest(Guid? ChangeId = null);
