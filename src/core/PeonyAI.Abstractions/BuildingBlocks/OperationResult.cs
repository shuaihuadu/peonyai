// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>应用操作结果，不携带 HTTP 状态或请求上下文。</summary>
/// <typeparam name="T">业务结果类型。</typeparam>
/// <param name="Value">业务结果。</param>
/// <param name="Error">失败原因。</param>
/// <param name="IsMissing">是否缺少目标资源。</param>
public sealed record OperationResult<T>(T? Value, ErrorDescriptor? Error = null, bool IsMissing = false);
