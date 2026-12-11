// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>描述不依赖传输协议和语言的应用错误。</summary>
/// <param name="Code">稳定的机器可读错误码。</param>
/// <param name="Kind">应用失败类别。</param>
public sealed record ErrorDescriptor(string Code, ErrorKind Kind);
