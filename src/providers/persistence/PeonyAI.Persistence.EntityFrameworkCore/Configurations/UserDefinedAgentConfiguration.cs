// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

/// <summary>配置技能标识数组的 JSON 转换与变更跟踪，不指定数据库专属列类型。</summary>
internal sealed class UserDefinedAgentConfiguration : IEntityTypeConfiguration<UserDefinedAgentEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<UserDefinedAgentEntity> builder)
    {
        // 按内容比较并复制数组快照，避免 EF 按引用判断而遗漏数组元素的就地修改。
        builder.Property(row => row.SkillIds).HasConversion(
            ids => JsonSerializer.Serialize(ids, JsonSerializerOptions.Default),
            json => JsonSerializer.Deserialize<string[]>(json, JsonSerializerOptions.Default)!,
            new ValueComparer<string[]>((left, right) => left!.SequenceEqual(right!),
                ids => ids.Aggregate(0, (hash, id) => HashCode.Combine(hash, id)), ids => ids.ToArray()));
    }
}
