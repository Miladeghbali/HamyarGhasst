namespace HamyarGhasst.Domain.Entities;

public class AuditLog
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public DateTimeOffset TimestampUtc { get; private set; }
    public string CorrelationId { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string ActorType { get; private set; } = string.Empty;
    public string ActorId { get; private set; } = string.Empty;
    public Guid? OrganizationId { get; private set; }
    public Guid? MerchantId { get; private set; }
    public string? EntityType { get; private set; }
    public string? EntityId { get; private set; }
    public string Outcome { get; private set; } = string.Empty;
    public string? DetailsJson { get; private set; }
    public string? IpAddress { get; private set; }

    private AuditLog() { }

    public AuditLog(
        DateTimeOffset timestampUtc,
        string correlationId,
        string action,
        string actorType,
        string actorId,
        string outcome,
        Guid? organizationId = null,
        Guid? merchantId = null,
        string? entityType = null,
        string? entityId = null,
        string? detailsJson = null,
        string? ipAddress = null)
    {
        TimestampUtc = timestampUtc;
        CorrelationId = correlationId;
        Action = action;
        ActorType = actorType;
        ActorId = actorId;
        Outcome = outcome;
        OrganizationId = organizationId;
        MerchantId = merchantId;
        EntityType = entityType;
        EntityId = entityId;
        DetailsJson = detailsJson;
        IpAddress = ipAddress;
    }
}
