using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Models;

namespace MrezhovaKarta.App;

public sealed partial class DeviceRow : ObservableObject
{
    public required string Mac { get; init; }
    [ObservableProperty] private bool _online;
    [ObservableProperty] private bool _isNew;
    [ObservableProperty] private bool _isKey;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private bool _nameGuess;
    [ObservableProperty] private string? _ip;
    [ObservableProperty] private string? _vendor;
    [ObservableProperty] private LinkKind _link;
    [ObservableProperty] private string _linkText = "";
    [ObservableProperty] private Brush _linkBrush = Brushes.Gray;
    [ObservableProperty] private string? _ap;
    [ObservableProperty] private string? _ssid;
    [ObservableProperty] private int? _signal;
    [ObservableProperty] private string? _signalText;
    [ObservableProperty] private Brush _signalBrush = Brushes.Black;
    [ObservableProperty] private DateTime _since;
    [ObservableProperty] private string _sinceText = "";
    [ObservableProperty] private int _outages;

    /// <summary>Sortable IP (192.168.1.9 before 192.168.1.10).</summary>
    public long IpSort => Ip is null ? long.MaxValue : IpKey(Ip);

    public static long IpKey(string ip) => ip.Split('.').Aggregate(0L, (acc, p) => acc * 256 + (long.TryParse(p, out var v) ? v : 0));

    public string SearchText => $"{Name} {Ip} {Mac} {Vendor} {Ap} {Ssid}".ToLowerInvariant();

    public static Brush BrushFor(LinkKind k) => k switch
    {
        LinkKind.Wired => (Brush)App.Current.FindResource("WiredBrush"),
        LinkKind.WiFi => (Brush)App.Current.FindResource("WifiBrush"),
        LinkKind.Virtual => (Brush)App.Current.FindResource("VirtualBrush"),
        _ => Brushes.Gray,
    };

    public static string LinkLabel(LinkKind k) => k switch
    {
        LinkKind.Wired => Loc.T("LinkWired"),
        LinkKind.WiFi => Loc.T("LinkWifi"),
        LinkKind.Virtual => Loc.T("LinkVirtual"),
        _ => Loc.T("LinkUnknown"),
    };

    public void Fill(Device d, Func<string?, string?> apName, int outages, DateTime? lastOutageEnd, DateTime nowUtc)
    {
        Online = d.Online;
        IsNew = d.IsNew(nowUtc);
        IsKey = d.IsKey;
        Name = Inventory.DisplayName(d);
        NameGuess = Inventory.NameIsGuess(d);
        Ip = d.Ip;
        OnPropertyChanged(nameof(IpSort));
        Vendor = d.Vendor;
        var link = WifiAssociator.EffectiveLink(d);
        // Not Wi-Fi, not virtual → most likely wired, but it is a guess: shown as "кабел?"
        var guessed = link == LinkKind.Unknown && d.ApSource == ApSource.None;
        if (guessed) link = LinkKind.Wired;
        Link = link;
        LinkText = LinkLabel(link) + (guessed ? "?" : "");
        LinkBrush = BrushFor(link);

        Ap = d.ApSource switch
        {
            ApSource.Exclusion => $"{apName(d.ApHost)} ({Loc.T("ByExclusion")})",
            ApSource.MikroTik or ApSource.Asus => apName(d.ApHost),
            _ => link == LinkKind.WiFi ? Loc.T("UnknownAp") : null,
        };
        Ssid = d.Ssid;
        Signal = d.SignalDbm;
        // ПОУКИ R6.1: dBm + word; "by exclusion" has no signal data; a stale AP shows when the data is from (R1.4)
        if (d.SignalDbm is { } s)
        {
            var q = SignalQuality.Of(s);
            SignalText = $"{s} dBm · {Loc.T(SignalQuality.LangKey(q))}";
            SignalBrush = q switch
            {
                SignalLevel.Bad => (Brush)App.Current.FindResource("Bad"),
                SignalLevel.Weak => (Brush)App.Current.FindResource("Warn"),
                _ => (Brush)App.Current.FindResource("Ok"),
            };
        }
        else
        {
            SignalText = d.ApSource == ApSource.Exclusion ? Loc.T("NoSignalData")
                : d.ApStale && d.ApSeen is { } seen ? string.Format(Loc.T("ApStaleFrom"), seen.ToLocalTime().ToString("HH:mm"))
                : null;
            SignalBrush = Brushes.Gray;
        }
        Since = d.Online ? (lastOutageEnd ?? d.FirstSeen) : d.LastSeen;
        SinceText = Since.ToLocalTime().ToString("dd.MM HH:mm");
        Outages = outages;
        OnPropertyChanged(nameof(SearchText));
    }
}

public sealed record WarningItem(string Text, bool Severe);

public sealed record RouterRow(string Name, string Host, string Kind, string State, bool Ok);

public sealed record EventRow(string Time, string Text, EventKind Kind);
