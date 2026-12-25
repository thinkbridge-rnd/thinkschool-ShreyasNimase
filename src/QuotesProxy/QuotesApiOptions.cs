namespace QuotesProxy;

public sealed class QuotesApiOptions
{
    public const string SectionName = "QuotesApi";

    public Uri? BaseUrl { get; init; }
    public string ClientId { get; init; } = "";

    public string Scope => $"api://{ClientId}/.default";
}
