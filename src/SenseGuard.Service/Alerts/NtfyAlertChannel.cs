using System.Text;
using Microsoft.Extensions.Options;
using SenseGuard.Core.Interfaces;
using SenseGuard.Core.Models;

namespace SenseGuard.Service.Alerts;

/// <summary>
/// Delivers alerts as push notifications through ntfy (https://ntfy.sh).
/// </summary>
public sealed class NtfyAlertChannel(IHttpClientFactory httpClientFactory, IOptions<NtfySettings> options)
    : IAlertChannel
{
    private readonly NtfySettings _settings = options.Value;

    public string Name => "ntfy";

    public async Task SendAsync(Alert alert, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_settings.Topic))
        {
            throw new InvalidOperationException(
                "ntfy topic is not configured. Set 'Ntfy:Topic' using dotnet user-secrets.");
        }

        var url = $"{_settings.ServerUrl.TrimEnd('/')}/{_settings.Topic}";

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(alert.Message, Encoding.UTF8, "text/plain")
        };

        var isCritical = alert.Severity == AlertSeverity.Critical;
        request.Headers.Add("Title", alert.Title);
        request.Headers.Add("Priority", isCritical ? "urgent" : "default");
        request.Headers.Add("Tags", isCritical ? "rotating_light" : "white_check_mark");

        var client = httpClientFactory.CreateClient();
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}