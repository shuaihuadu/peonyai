// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

internal sealed class ApprovalConfiguration : IEntityTypeConfiguration<ApprovalEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ApprovalEntity> builder)
    {
        builder.HasOne<TaskEntity>().WithMany().HasForeignKey(row => row.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}
