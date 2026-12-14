namespace OrdersApi.Services;

public sealed class FileAuditLog(TimeProvider timeProvider, ILogger<FileAuditLog> logger) : IAuditLog
{
    private const string AuditFilePath = "orders-audit.log";

    public async Task RecordOrderCreatedAsync(int orderId, CancellationToken cancellationToken)
    {
        var line = $"{timeProvider.GetUtcNow():o} order={orderId}{Environment.NewLine}";
        try
        {
            await File.AppendAllTextAsync(AuditFilePath, line, cancellationToken);
        }
        catch (IOException ex)
        {
            logger.LogError(ex, "Failed to write audit record for order {OrderId}", orderId);
            throw;
        }
    }
}
