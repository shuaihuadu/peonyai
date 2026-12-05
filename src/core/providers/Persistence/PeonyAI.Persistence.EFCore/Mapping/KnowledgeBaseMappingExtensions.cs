// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EFCore.Mapping;

internal static class KnowledgeBaseMappingExtensions
{
    public static KnowledgeBase ToModel(this KnowledgeBaseEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new KnowledgeBase
        {
            Id = entity.Id,
            OwnerUserId = entity.OwnerUserId,
            Name = entity.Name,
            Description = entity.Description,
            CreatedTime = entity.CreatedTime,
            UpdatedTime = entity.UpdatedTime,
        };
    }

    public static KnowledgeBaseEntity ToEntity(this KnowledgeBase model)
    {
        ArgumentNullException.ThrowIfNull(model);

        return new KnowledgeBaseEntity
        {
            Id = model.Id,
            OwnerUserId = model.OwnerUserId,
            Name = model.Name,
            Description = model.Description,
            CreatedTime = model.CreatedTime,
            UpdatedTime = model.UpdatedTime,
        };
    }
}
