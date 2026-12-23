using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using MrezhovaKarta.Core;

namespace MrezhovaKarta.App;

public sealed partial class ImportRow : ObservableObject
{
    [ObservableProperty] private bool _take;
    [ObservableProperty] private string _name = "";
    public required string Mac { get; init; }
    public string? Ip { get; init; }
    public string Now { get; init; } = "";
    public string Source { get; init; } = "";
    public string Hint { get; init; } = "";
    public bool Uncertain { get; init; }
}

public partial class ImportPreviewWindow : Window
{
    private readonly List<ImportRow> _rows;

    public ImportPreviewWindow(string file, List<NameCandidate> candidates)
    {
        InitializeComponent();
        var inv = App.Engine.Inventory;
        _rows = candidates.Select(c =>
        {
            var d = inv.Get(c.Mac);
            var now = d is null ? Loc.T("ImportNotSeen")
                : $"{Inventory.DisplayName(d)} · {d.Ip}{(d.Online ? "" : " (" + Loc.T("FilterOffline").ToLowerInvariant() + ")")}";
            var hint = c.Uncertain ? Loc.T("ImportUncertain")
                : d?.ManualName is not null ? Loc.T("ImportManualWins") : "";
            return new ImportRow
            {
                Take = !c.Uncertain,
                Name = c.Name,
                Mac = c.Mac,
                Ip = c.Ip,
                Now = now,
                Source = $"{c.Sheet}:{c.Row}",
                Hint = hint,
                Uncertain = c.Uncertain,
            };
        }).ToList();
        Grid.ItemsSource = _rows;
        InfoText.Text = string.Format(Loc.T("ImportInfo"), System.IO.Path.GetFileName(file));
        UpdateCount();
        foreach (var r in _rows) r.PropertyChanged += (_, _) => UpdateCount();
    }

    private void UpdateCount() =>
        CountText.Text = $"{_rows.Count(r => r.Take)} / {_rows.Count}";

    private void Grid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e) =>
        Dispatcher.BeginInvoke(UpdateCount);

    public (int Applied, int Pending) Result { get; private set; }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        Grid.CommitEdit(DataGridEditingUnit.Row, true);
        var chosen = _rows.Where(r => r.Take && !string.IsNullOrWhiteSpace(r.Name))
            .Select(r => new NameCandidate(r.Mac, r.Name.Trim(), r.Ip, "", 0, false));
        Result = NameImport.Apply(App.Engine.Inventory, chosen);
        DialogResult = true;
    }
}
