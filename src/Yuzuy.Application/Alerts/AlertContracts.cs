namespace Yuzuy.Application.Alerts;

public interface IAlertDispatcher
{
    Task DispatchAsync(AlertEvent alert, CancellationToken ct);
}

public interface IPushNotificationSender
{
    Task<PushSendStatus> SendAsync(
        string pushToken,
        string platform,
        PushNotificationMessage message,
        CancellationToken ct);
}

public interface IAlertRecipientRepository
{
    Task<IReadOnlyList<TeamAlertRecipient>> GetTeamRecipientsAsync(Guid teamId, CancellationToken ct);

    Task DeleteDevicesAsync(IReadOnlyCollection<Guid> installationIds, CancellationToken ct);
}
