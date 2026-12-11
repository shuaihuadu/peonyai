// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

internal sealed class TaskEventConfiguration : IEntityTypeConfiguration<TaskEventEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TaskEventEntity> builder)
    {
        builder.HasOne<TaskEntity>().WithMany().HasForeignKey(row => row.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}
