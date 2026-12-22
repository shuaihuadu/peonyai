// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>表示应用失败的类别。</summary>
public enum ErrorKind
{
    /// <summary>表示请求无效。</summary>
    InvalidRequest,

    /// <summary>表示目标资源不存在。</summary>
    NotFound,

    /// <summary>表示意外的内部失败。</summary>
    Internal,

    /// <summary>表示当前资源状态与请求冲突。</summary>
    Conflict,
}
