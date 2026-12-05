// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Worker.KnowledgeBase;

internal sealed class KnowledgeBaseDocumentParseWorker(
    IQueueProvider queueProvider,
    IServiceScopeFactory scopeFactory,
    ILogger<KnowledgeBaseDocumentParseWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (MessageEnvelope<KnowledgeBaseDocumentParseRequest> message in queueProvider
            .DequeueAsync<KnowledgeBaseDocumentParseRequest>(KnowledgeBaseDocumentParseRequest.QueueName, stoppingToken)
            .ConfigureAwait(false))
        {
            try
            {
                await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                KnowledgeBaseDocumentParseHandler handler = scope.ServiceProvider.GetRequiredService<KnowledgeBaseDocumentParseHandler>();
                await handler.HandleAsync(message.Payload.DocumentId, stoppingToken).ConfigureAwait(false);
                await queueProvider.AcknowledgeAsync(KnowledgeBaseDocumentParseRequest.QueueName, message.MessageId, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Knowledge base document message {MessageId} failed.", message.MessageId);
                await queueProvider.NegativeAcknowledgeAsync(KnowledgeBaseDocumentParseRequest.QueueName, message.MessageId, stoppingToken).ConfigureAwait(false);
            }
        }
    }
}