// Copyright (c) ShuaiHua Du. All rights reserved.

using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PeonyAI.Persistence.EFCore.Configurations;

internal sealed class KnowledgeBaseDocumentEntityConfiguration : IEntityTypeConfiguration<KnowledgeBaseDocumentEntity>
{
    public void Configure(EntityTypeBuilder<KnowledgeBaseDocumentEntity> builder)
    {
        builder.HasKey(document => document.Id);
        builder.HasIndex(document => new { document.KnowledgeBaseId, document.CreatedTime });
        builder.HasIndex(document => document.ParseStatus);
        builder.Property(document => document.FileName).IsRequired().HasMaxLength(255);
        builder.Property(document => document.ContentType).IsRequired().HasMaxLength(255);
        builder.Property(document => document.StorageContainer).IsRequired().HasMaxLength(128);
        builder.Property(document => document.StorageKey).IsRequired().HasMaxLength(1024);
        builder.Property(document => document.ExtractedTextStorageKey).HasMaxLength(1024);
        builder.Property(document => document.ParseStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(document => document.FailureReason).HasMaxLength(2000);
        builder.HasOne<KnowledgeBaseEntity>()
            .WithMany()
            .HasForeignKey(document => document.KnowledgeBaseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserEntity>()
            .WithMany()
            .HasForeignKey(document => document.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
