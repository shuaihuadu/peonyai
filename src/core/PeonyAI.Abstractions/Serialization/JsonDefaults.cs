// Copyright (c) ShuaiHua Du. All rights reserved.

using System.Text.Json;

namespace PeonyAI.Abstractions.Serialization;

/// <summary>
/// 提供全仓库统一的 JSON 序列化配置实例，避免各模块重复创建不一致的 <see cref="JsonSerializerOptions"/>。
/// </summary>
public static class JsonDefaults
{
    /// <summary>
    /// 获取标准 Web 风格（小驼峰、大小写不敏感）的序列化选项。
    /// </summary>
    public static JsonSerializerOptions Web { get; } = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// 获取带字符串枚举转换器的 Web 风格序列化选项。
    /// </summary>
    public static JsonSerializerOptions WebWithStringEnums { get; } = CreateWebWithStringEnums();

    private static JsonSerializerOptions CreateWebWithStringEnums()
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
