namespace Heartbeat.Server.Authentication;

public sealed class LocalAccessOptions
{
    public const string SectionName = "LocalAccess";

    public bool Enabled { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string CookieName { get; set; } = "heartbeat.local";
    public string CookiePath { get; set; } = "/heartbeat";
    public bool PublicDashboard { get; set; } = true;
}
