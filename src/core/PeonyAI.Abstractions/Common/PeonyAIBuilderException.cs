// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// Builder DSL 装配期异常：Provider 重复注册 / 缺失必需 Provider 等。
/// </summary>
public class PeonyAIBuilderException : Exception
{
    /// <summary>
    /// 使用指定错误消息初始化异常。
    /// </summary>
    /// <param name="message">描述错误的消息。</param>
    public PeonyAIBuilderException(string message) : base(message)
    {
    }

    /// <summary>
    /// 使用指定错误消息和内部异常初始化异常。
    /// </summary>
    /// <param name="message">描述错误的消息。</param>
    /// <param name="innerException">导致当前异常的异常。</param>
    public PeonyAIBuilderException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
