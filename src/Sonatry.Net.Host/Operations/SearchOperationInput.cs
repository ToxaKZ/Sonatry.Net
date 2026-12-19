namespace Sonatry.Net.Host;

public sealed record SearchOperationInput(string Query, int Offset = 0, int Limit = 50);
