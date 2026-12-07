// Copyright (c) ShuaiHua Du. All rights reserved.

using System.ClientModel;
using Anthropic;
using Microsoft.Extensions.AI;
using OpenAI;
using PeonyAI.Abstractions.Models;

namespace PeonyAI.Models;

/// <summary>
/// 根据模型提供方配置创建统一的 <see cref="IChatClient"/>，支持 OpenAI Chat Completion、Claude Messages（官方 Anthropic SDK）与兼容接口。
/// </summary>
/// <param name="secretStore">进程内模型密钥存储。</param>
/// <param name="httpClientFactory">HTTP 客户端工厂。</param>
public sealed class ChatClientFactory(
    IModelSecretStore secretStore,
    IHttpClientFactory httpClientFactory)
{
    private const string DefaultClaudeBaseUrl = "https://api.anthropic.com";

    /// <summary>
    /// 按指定模型提供方配置构建 <see cref="IChatClient"/>。
    /// </summary>
    /// <param name="config">模型提供方配置。</param>
    /// <param name="overrideModelId">可选覆盖模型名称。</param>
    /// <returns>统一对话客户端实例。</returns>
    public IChatClient CreateClient(ModelProviderConfig config, string? overrideModelId = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        string modelId = string.IsNullOrWhiteSpace(overrideModelId) ? config.DefaultModel : overrideModelId.Trim();
        if (string.IsNullOrWhiteSpace(modelId))
        {
            throw new InvalidOperationException($"Model name is required for provider '{config.Name}'.");
        }

        string? apiKey = secretStore.GetSecret(config.Id);

        return config.Kind switch
        {
            ModelProviderKind.OpenAIChatCompletion => CreateOpenAIClient(apiKey, config.BaseUrl, modelId, requireKey: true),
            ModelProviderKind.OpenAICompatible => CreateOpenAIClient(apiKey, config.BaseUrl, modelId, requireKey: false),
            ModelProviderKind.ClaudeMessages => this.CreateClaudeClient(apiKey, config.BaseUrl, modelId),
            _ => throw new NotSupportedException($"Unsupported model provider kind: {config.Kind}."),
        };
    }

    /// <summary>
    /// 测试指定模型提供方的连通性。
    /// </summary>
    /// <param name="config">模型提供方配置。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>连通性测试结果。</returns>
    public async Task<ModelConnectionTestResult> TestConnectionAsync(
        ModelProviderConfig config,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        try
        {
            using IChatClient client = this.CreateClient(config);
            ChatOptions options = new() { MaxOutputTokens = 16 };
            ChatResponse response = await client.GetResponseAsync(
                [new ChatMessage(ChatRole.User, "Reply with OK.")],
                options,
                cancellationToken).ConfigureAwait(false);
            return new ModelConnectionTestResult(true, response.Text ?? "OK");
        }
        catch (Exception ex)
        {
            return new ModelConnectionTestResult(false, ex.Message);
        }
    }

    private static IChatClient CreateOpenAIClient(string? apiKey, string? baseUrl, string modelId, bool requireKey)
    {
        if (requireKey && string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("API key is required for OpenAI Chat Completion provider.");
        }

        string effectiveKey = string.IsNullOrWhiteSpace(apiKey) ? "local-no-key" : apiKey;
        ApiKeyCredential credential = new(effectiveKey);
        OpenAIClientOptions options = new();
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            options.Endpoint = new Uri(baseUrl.Trim());
        }

        OpenAIClient openAIClient = new(credential, options);
        return openAIClient.GetChatClient(modelId).AsIChatClient();
    }

    private OwnedChatClient CreateClaudeClient(string? apiKey, string? baseUrl, string modelId)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("API key is required for Claude Messages provider.");
        }

        string effectiveBaseUrl = string.IsNullOrWhiteSpace(baseUrl)
            ? DefaultClaudeBaseUrl
            : baseUrl.Trim().TrimEnd('/');
        if (effectiveBaseUrl.EndsWith("/v1/messages", StringComparison.OrdinalIgnoreCase))
        {
            effectiveBaseUrl = effectiveBaseUrl[..^"/v1/messages".Length];
        }
        else if (effectiveBaseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            effectiveBaseUrl = effectiveBaseUrl[..^"/v1".Length];
        }

        HttpClient httpClient = httpClientFactory.CreateClient("claude-messages");
        AnthropicClient? anthropicClient = null;
        try
        {
            anthropicClient = new AnthropicClient
            {
                ApiKey = apiKey,
                BaseUrl = effectiveBaseUrl,
                HttpClient = httpClient,
            };
            IChatClient inner = anthropicClient.AsIChatClient(modelId);
            OwnedChatClient wrapped = new(inner, anthropicClient);
            anthropicClient = null;
            return wrapped;
        }
        finally
        {
            anthropicClient?.Dispose();
        }
    }

    private sealed class OwnedChatClient(IChatClient innerClient, IDisposable owner) : DelegatingChatClient(innerClient)
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                owner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
