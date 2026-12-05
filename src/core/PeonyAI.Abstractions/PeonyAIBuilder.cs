// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// <see cref="IPeonyAIBuilder"/> 的唯一内部实现；构造仅供 <see cref="PeonyAIServiceCollectionExtensions"/> 调用。
/// </summary>
internal sealed class PeonyAIBuilder(IServiceCollection services, IConfiguration configuration) : IPeonyAIBuilder
{
    private readonly List<Action<PeonyAIOptions>> _optionsConfigurators = [];
    private bool _built;

    public IServiceCollection Services { get; } = services;

    public IConfiguration Configuration { get; } = configuration;

    public IPeonyAIBuilder ConfigureOptions(Action<PeonyAIOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        this._optionsConfigurators.Add(configure);

        return this;
    }

    public IServiceCollection Build()
    {
        if (this._built)
        {
            throw new InvalidOperationException("AddPeonyAI().Build() 已调用，不可重入。");
        }

        this._built = true;

        foreach (Action<PeonyAIOptions> configurator in this._optionsConfigurators)
        {
            this.Services.Configure(configurator);
        }

        this.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<PeonyAIOptions>, PeonyAIOptionsValidator>());

        this.EnsureRequiredPortRegistered<IPersistenceProvider>("IPersistenceProvider", "UseSqlServer/UsePostgres");
        this.EnsureRequiredPortRegistered<IFileStorageProvider>("IFileStorageProvider", "UseLocalFileSystemFileStorage/UseMinIOFileStorage/UseAzureBlobFileStorage");
        this.EnsureRequiredPortRegistered<ICacheProvider>("ICacheProvider", "UseInMemoryCache/UseRedisCache");
        this.EnsureRequiredPortRegistered<IQueueProvider>("IQueueProvider", "UseChannelsQueue/UseRedisQueue");

        return this.Services;
    }

    private void EnsureRequiredPortRegistered<TPort>(string portName, string suggestion)
        where TPort : class
    {
        if (!this.Services.Any(d => d.ServiceType == typeof(TPort)))
        {
            throw new PeonyAIBuilderException($"未注册 {portName}；请调用 .{suggestion} 之一。");
        }
    }
}
