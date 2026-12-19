namespace Sonatry.Configuration;

public interface IInterfacePlugin : IPlugin
{
    string Id { get; }
    string InterfaceKind { get; }
    PluginDefinition IPlugin.Definition => new(Id, InterfaceKind + "-interface", Id, []) { Roles = [InterfaceKind] };
}
