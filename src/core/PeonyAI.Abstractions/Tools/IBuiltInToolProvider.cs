// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Tools;

/// <summary>
/// 定义系统内置工具的扩展注册契约。
/// </summary>
public interface IBuiltInToolProvider
{
    /// <summary>
    /// 获取当前提供器公开的内置工具描述。
    /// </summary>
    BuiltInToolDescriptor Descriptor { get; }
}
