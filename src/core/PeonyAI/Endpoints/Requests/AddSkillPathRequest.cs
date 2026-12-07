// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Endpoints.Requests;

/// <summary>
/// 表示添加本地技能目录路径的请求体。
/// </summary>
/// <param name="Path">获取技能目录绝对或相对路径。</param>
public sealed record AddSkillPathRequest(string Path);
