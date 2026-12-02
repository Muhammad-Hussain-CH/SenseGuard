namespace SenseGuard.Service.Alerts;

public sealed class NtfySettings
{
    public string ServerUrl { get; set; } = "https://ntfy.sh";

    /// <summary>Keep this secret: anyone who knows the topic can read the alerts.</summary>
    public string Topic { get; set; } = "";
}