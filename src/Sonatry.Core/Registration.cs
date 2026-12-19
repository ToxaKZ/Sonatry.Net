using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sonatry.Net;

namespace Sonatry.Core;

public static class Registration
{
    public static IServiceCollection AddSonatryCore(this IServiceCollection services, int inferenceConcurrency = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(inferenceConcurrency, 1);
        services.TryAddSingleton(new NativeCoreConfiguration(new EngineConfiguration(new Dictionary<string, CorePlugin>
        {
            ["wav"] = new("wav", new()), ["fixed"] = new("fixed", new())
        }, inferenceConcurrency)));
        services.TryAddSingleton<CoreHost>();
        services.TryAddSingleton<INativeEngineControl>(provider => provider.GetRequiredService<CoreHost>());
        return services;
    }
}
