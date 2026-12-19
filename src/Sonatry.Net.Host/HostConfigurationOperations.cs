using Sonatry.Api;

namespace Sonatry.Net.Host;

internal static class HostConfigurationOperations
{
    public static void Register(HostOperationBuilder b, HostOperations o)
    {
        b.Add<EmptyOperationInput, ConfigurationSnapshot>("config.get", "Настройки, плагины и профили", "settings", ["configure"], (_, a) => o.Configuration(a));
        b.Add<ConfigurationMutation, ConfigurationSnapshot>("config.mutate", "Изменить модуль, профиль или интерфейс", "settings", ["configure"], (i, a) => o.MutateConfiguration(a, i),
            description: "addPlugin, setPlugin, enablePlugin, removePlugin, addProfile, setProfile, setHost, enableInterface. Processing settings require config.reload; HTTP switches immediately.");
        b.AddAsync<ConfigurationUpdate, ConfigurationSnapshot>("config.update", "Сохранить конфигурацию с проверкой ревизии", "settings", ["configure"], (i, a, _) =>
        {
            return o.PutConfiguration(a, i);
        }, revisionField: "expectedRevision");
        b.AddAsync<EmptyOperationInput, ConfigurationSnapshot>("config.reload", "Применить сохранённые настройки обработки", "settings", ["configure"], (_, a, _) => o.Reload(a));
        b.Add<EmptyOperationInput, IReadOnlyList<string>>("credentials.list", "Имена настроенных ключей", "credentials", ["configure"], (_, a) => o.Credentials(a));
        b.Add<CredentialWriteOperationInput, OperationAcknowledgement>("credentials.set", "Сохранить ключ провайдера", "credentials", ["configure"], (i, a) => { o.SetCredential(a, i.Name, i.Value); return new(); }, sensitive: true,
            description: "Enter secrets directly in a trusted CLI/TUI/Web form. Values are never returned; do not send provider keys through an LLM.");
        b.AddConfirmed<CredentialOperationInput, bool>("credentials.remove", "Удалить сохранённый ключ", "credentials", ["configure"], (i, a, confirmed) => o.RemoveCredential(a, i.Name, confirmed));
    }
}
