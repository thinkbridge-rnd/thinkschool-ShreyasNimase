namespace OrdersApi.Services;

public interface IAuditLog
{
    Task RecordOrderCreatedAsync(int orderId, CancellationToken cancellationToken);
}
