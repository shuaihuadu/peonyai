// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Models;

/// <summary>
/// 表示模型提供方连通性测试的结果。
/// </summary>
/// <param name="Success">获取测试是否成功。</param>
/// <param name="Message">获取返回内容或错误说明。</param>
public sealed record ModelConnectionTestResult(bool Success, string Message);
