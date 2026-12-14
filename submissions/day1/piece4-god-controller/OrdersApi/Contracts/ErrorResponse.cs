using System.Text.Json.Serialization;

namespace OrdersApi.Contracts;

public sealed record ErrorResponse(
    string Error,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Available = null);
