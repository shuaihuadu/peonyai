// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

internal sealed class RunUsageChatClient(IChatClient innerClient, string selectedModel) : DelegatingChatClient(innerClient)
{
    private readonly Lock _gate = new();
    private readonly HashSet<string> _models = new(StringComparer.Ordinal);
    private long? _tokens = 0;
    private int _calls;

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        ChatResponse response = await base.GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
        this.Record(response.ModelId, options?.ModelId, response.Usage is { } usage
            ? ReadTotal(usage.TotalTokenCount, usage.InputTokenCount, usage.OutputTokenCount) : null);
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        string? reportedModel = null;
        long? total = null;
        long? input = null;
        long? output = null;
        await foreach (ChatResponseUpdate update in base.GetStreamingResponseAsync(messages, options, cancellationToken).ConfigureAwait(false))
        {
            reportedModel = update.ModelId ?? reportedModel;
            foreach (UsageContent usage in update.Contents.OfType<UsageContent>())
            {
                total = MergeReading(total, usage.Details.TotalTokenCount);
                input = MergeReading(input, usage.Details.InputTokenCount);
                output = MergeReading(output, usage.Details.OutputTokenCount);
            }

            yield return update;
        }

        this.Record(reportedModel, options?.ModelId, ReadTotal(total, input, output));
    }

    public RunCompletedEvent Complete()
    {
        lock (this._gate)
        {
            return new("Completed")
            {
                ModelId = this._models.Count > 0 ? string.Join(", ", this._models.Order(StringComparer.Ordinal)) : selectedModel,
                TotalTokenCount = this._calls > 0 ? this._tokens : null,
            };
        }
    }

    private void Record(string? reportedModel, string? requestedModel, long? usage)
    {
        lock (this._gate)
        {
            this._models.Add(!string.IsNullOrWhiteSpace(reportedModel) ? reportedModel : requestedModel ?? selectedModel);
            this._calls++;
            this._tokens = Sum(this._tokens, usage);
        }
    }

    private static long? MergeReading(long? current, long? next) => next is null || current == next
        ? current : current is null ? next : -1;

    private static long? ReadTotal(long? total, long? input, long? output) => total is null ? Sum(input, output) : total >= 0 ? total : null;

    private static long? Sum(long? first, long? second) => first is >= 0 && second is >= 0 && first <= long.MaxValue - second
        ? first + second : null;
}
