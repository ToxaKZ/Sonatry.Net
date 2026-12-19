using System.Text.Json;
using Sonatry.Api;
using Sonatry.Presentation;

namespace Sonatry.Net.Host;

internal static class HostPresentationOperations
{
    public static void Register(HostOperationBuilder b, HostOperations o)
    {
        b.Add<PanelListOperationInput, IReadOnlyList<PanelDefinition>>("panels.list", "Панели модулей", "plugins", ["read"], (i, a) => o.Panels(a, i.Screen));
        b.AddAsync<PanelReadCommand, IReadOnlyList<PanelSnapshot>>("panels.read-many", "Панели для видимых и выбранной реплик", "plugins", ["read"], (i, a, t) => o.ReadPanels(a, i, t));
        b.AddAsync<PanelReadOperationInput, PanelSnapshot>("panels.read", "Данные панели модуля", "plugins", ["read"], (i, a, t) => o.Panel(a, i.PanelId, i.Screen, i.SessionId, t, i.Sources, i.SelectedSource));
        b.AddAsync<PanelActionOperationInput, OperationAcknowledgement>("panels.invoke", "Выполнить команду панели", "plugins", ["control"], async (i, a, t) => { await o.PanelAction(a, i.PanelId, i.Command, t); return new(); });
        b.Add<EmptyOperationInput, IReadOnlyList<SessionQueryDefinition>>("queries.list", "Запросы внешних модулей", "plugins", ["read"], (_, a) => o.ListSessionQueries(a));
        b.AddAsync<QueryOperationInput, JsonElement>("queries.read", "Вызвать запрос модуля", "plugins", ["read"], (i, a, t) => o.ReadSessionQueryAsync(a, i.QueryId, i.SessionId, t));
    }
}
