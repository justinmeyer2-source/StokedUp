using StokedUp.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace StokedUp.Services.Contracts
{
    public sealed record ExpirationAlert(
    StokpileItemTable Item,
    string NotificationKey,
    bool IsExpired,
    bool IsRead,
    ExpirationNotificationType? DueNotification = null);
}
