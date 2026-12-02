using SenseGuard.Core.Models;

namespace SenseGuard.Core.Interfaces;

/// <summary>
/// A way of delivering alerts to people (ntfy, email, SMS...).
/// New channels can be added without changing the alert engine.
/// </summary>
public interface IAlertChannel
{
    string Name { get; }

    Task SendAsync(Alert alert, CancellationToken cancellationToken = default);
}