// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Abstractions.Profiles;

/// <summary>
/// 表示保存在本机的用户个人资料与协作偏好（无需账号登录）。
/// </summary>
/// <param name="Id">获取资料唯一标识。</param>
/// <param name="Name">获取用户称呼。</param>
/// <param name="Role">获取用户身份或岗位。</param>
/// <param name="Tone">获取偏好的沟通风格（如 concise / detailed / formal）。</param>
/// <param name="Bio">获取希望智能体了解的背景说明。</param>
/// <param name="IsActive">获取是否为当前激活身份。</param>
/// <param name="UpdatedAt">获取最后更新时间。</param>
public sealed record UserProfile(
    string Id,
    string Name,
    string Role,
    string Tone,
    string Bio,
    bool IsActive,
    DateTimeOffset UpdatedAt);
