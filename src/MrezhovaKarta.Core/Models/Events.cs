namespace MrezhovaKarta.Core.Models;

public enum EventKind
{
    NewDevice = 1,
    WentOffline = 2,
    CameOnline = 3,
    ApChanged = 4,
    WeakSignal = 5,
    MacReplaced = 6,
    Info = 7,
    Error = 8,
}

public sealed record NetEvent(long Id, DateTime TimeUtc, EventKind Kind, string? Mac, string Text);

public sealed record Outage(string Mac, DateTime StartUtc, DateTime? EndUtc);

public enum RouterKind
{
    MikroTik = 1,
    Asus = 2,
    None = 3, // AP without readable API — used only to list its SSIDs for "exclusion"
    Snmp = 4, // any managed switch/router/AP via SNMP (community in User)
}

public sealed class RouterConfig
{
    public long Id { get; set; }
    public RouterKind Kind { get; set; }
    public required string Host { get; set; }
    public int Port { get; set; }
    public bool UseHttps { get; set; }
    public string? User { get; set; }
    public string? DisplayName { get; set; }
    public bool Enabled { get; set; } = true;
    public string? Ssids { get; set; } // for Kind=None, comma separated
    public string? LastError { get; set; }
    public DateTime? LastOk { get; set; }
}

public sealed class ScheduledRestart
{
    public long Id { get; set; }
    public required string Mac { get; set; }
    public TimeOnly From { get; set; }
    public TimeOnly To { get; set; }
    public int MaxMinutes { get; set; } = 10;
}
