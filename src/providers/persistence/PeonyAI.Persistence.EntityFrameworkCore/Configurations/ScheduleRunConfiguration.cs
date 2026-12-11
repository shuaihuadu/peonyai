// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

internal sealed class ScheduleRunConfiguration : IEntityTypeConfiguration<ScheduleRunEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ScheduleRunEntity> builder)
    {
        builder.HasOne<ScheduleEntity>().WithMany().HasForeignKey(row => row.ScheduleId).OnDelete(DeleteBehavior.Cascade);
    }
}
