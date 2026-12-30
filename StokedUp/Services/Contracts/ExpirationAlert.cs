using StokedUp.Models;

namespace StokedUp.Services.Contracts
{
    public sealed record ExpirationAlert(
    StokpileItemTable Item,
    string NotificationKey,
    bool IsExpired,
    bool IsRead);
}
