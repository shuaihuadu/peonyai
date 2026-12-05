// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Persistence.EFCore.Mapping;

internal static class KnowledgeBaseDocumentMappingExtensions
{
    public static KnowledgeBaseDocument ToModel(this KnowledgeBaseDocumentEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new KnowledgeBaseDocument
        {
            Id = entity.Id,
            KnowledgeBaseId = entity.KnowledgeBaseId,
            OwnerUserId = entity.OwnerUserId,
            FileName = entity.FileName,
            ContentType = entity.ContentType,
            SizeBytes = entity.SizeBytes,
            StorageContainer = entity.StorageContainer,
            StorageKey = entity.StorageKey,
            ExtractedTextStorageKey = entity.ExtractedTextStorageKey,
            ParseStatus = entity.ParseStatus,
            FailureReason = entity.FailureReason,
            CreatedTime = entity.CreatedTime,
            UpdatedTime = entity.UpdatedTime,
        };
    }

    public static KnowledgeBaseDocumentEntity ToEntity(this KnowledgeBaseDocument model)
    {
        ArgumentNullException.ThrowIfNull(model);

        return new KnowledgeBaseDocumentEntity
        {
            Id = model.Id,
            KnowledgeBaseId = model.KnowledgeBaseId,
            OwnerUserId = model.OwnerUserId,
            FileName = model.FileName,
            ContentType = model.ContentType,
            SizeBytes = model.SizeBytes,
            StorageContainer = model.StorageContainer,
            StorageKey = model.StorageKey,
            ExtractedTextStorageKey = model.ExtractedTextStorageKey,
            ParseStatus = model.ParseStatus,
            FailureReason = model.FailureReason,
            CreatedTime = model.CreatedTime,
            UpdatedTime = model.UpdatedTime,
        };
    }
}
