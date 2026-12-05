// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PeonyAI.Persistence.EFCore.Configurations;

internal sealed class KnowledgeBaseEntityConfiguration : IEntityTypeConfiguration<KnowledgeBaseEntity>
{
    public void Configure(EntityTypeBuilder<KnowledgeBaseEntity> builder)
    {
        builder.ToTable("knowledge_bases");
        builder.HasKey(knowledgeBase => knowledgeBase.Id);
        builder.Property(knowledgeBase => knowledgeBase.Name).IsRequired().HasMaxLength(100);
        builder.Property(knowledgeBase => knowledgeBase.Description).IsRequired().HasMaxLength(500);
        builder.HasOne<UserEntity>()
            .WithMany()
            .HasForeignKey(knowledgeBase => knowledgeBase.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}