namespace Sonatry.Configuration;

public interface IPlugin
{
    PluginDefinition Definition { get; }
    T? GetCapability<T>() where T : class => this as T;
}
