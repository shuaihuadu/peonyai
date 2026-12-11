// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

internal sealed class FileChangeConfiguration : IEntityTypeConfiguration<FileChangeEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<FileChangeEntity> builder)
    {
        builder.Property(row => row.ChangeType).HasConversion<string>();
        builder.HasOne<TaskEntity>().WithMany().HasForeignKey(row => row.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}
