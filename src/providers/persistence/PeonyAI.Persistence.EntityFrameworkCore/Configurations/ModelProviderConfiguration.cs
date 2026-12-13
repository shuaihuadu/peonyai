// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EntityFrameworkCore;

internal sealed class ModelProviderConfiguration : IEntityTypeConfiguration<ModelProviderEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ModelProviderEntity> builder)
    {
        builder.Property(row => row.ApiFormat).HasConversion<string>();
        builder.Property(row => row.EndpointType).HasConversion<string>();
        builder.Property(row => row.AuthenticationMethod).HasConversion<string>();
    }
}
