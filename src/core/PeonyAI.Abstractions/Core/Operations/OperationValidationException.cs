// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>业务操作未通过参数校验。</summary>
/// <param name="error">可供调用方识别的错误。</param>
/// <param name="message">诊断消息。</param>
/// <param name="paramName">参数名。</param>
public sealed class OperationValidationException(ErrorDescriptor error, string message, string paramName)
    : ArgumentException(message, paramName)
{
    /// <summary>获取业务错误。</summary>
    public ErrorDescriptor Error { get; } = error;
}
