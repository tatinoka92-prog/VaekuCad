using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Autodesk.AutoCAD.Windows;
using Vk.Core.Checks;

namespace Vk.Cad;

/// <summary>Një rresht i paletës (vetëm tekst, për DataGrid).</summary>
public sealed class CheckRow
{
    public string Statusi { get; init; } = "";
    public string Elementi { get; init; } = "";
    public string Marka { get; init; } = "";
    public string Akset { get; init; } = "";
    public string Kati { get; init; } = "";
    public string Seksioni { get; init; } = "";
    public string Vendosur { get; init; } = "";
    public string AsNev { get; init; } = "";
    public string AsVend { get; init; } = "";
    public string Duhet { get; init; } = "";
    public string Burimi { get; init; } = "";
    public string Detajet { get; init; } = "";
    public Status Status { get; init; }
    public ElementCheck Source { get; init; } = null!;

    public static CheckRow From(ElementCheck e) => new()
    {
        Statusi = e.Verdict, Elementi = e.CatName, Marka = e.Mark, Akset = e.Where, Kati = e.Level, Seksioni = e.Section,
        Vendosur = e.Provided, AsNev = e.AsReq > 0 ? $"{e.AsReq:0}" : "", AsVend = e.AsProv > 0 ? $"{e.AsProv:0}" : "",
        Duhet = e.Need, Burimi = e.Origin, Status = e.Status, Source = e,
        Detajet = string.Join("\n", e.Lines.Select(l => $"{(l.Ok ? "✓" : "✗")} {l.Name}: {l.Value}  (kufiri {l.Limit})  –  {l.Ref}{(l.Ok || l.Fix.Length == 0 ? "" : "  →  " + l.Fix)}")),
    };
}

/// <summary>
/// Paleta "VAEKU – Kontrolli i armimit": për çdo element KALON / NUK KALON / PA ARMIM, sa mungon
/// dhe kontrollet e normës (EC2/EC8/MIDAS) në detaje. Klik i dyfishtë → zmadhon fletën e elementit.
/// </summary>
public static class CheckPalette
{
    static PaletteSet? _ps;
    static CheckView? _view;

    public static Action<ElementCheck>? OnOpen;

    public static void Show(List<ElementCheck> list, string title)
    {
        if (_ps is null)
        {
            _ps = new PaletteSet("VAEKU – Kontrolli i armimit", new Guid("6b1f7c3e-2a51-4d5e-9a3e-5f2b9c0d7a11"))
            {
                MinimumSize = new System.Drawing.Size(600, 250),
                Style = PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowPropertiesMenu,
            };
            _view = new CheckView();
            _ps.AddVisual("Kontrolli", _view);
            _ps.Size = new System.Drawing.Size(1100, 420);
        }
        _view!.Set(list, title);
        _ps.Visible = true;
    }
}

public sealed class CheckView : UserControl
{
    readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
        RowDetailsVisibilityMode = DataGridRowDetailsVisibilityMode.VisibleWhenSelected, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        FontSize = 12,
    };
    readonly TextBlock _sum = new() { Margin = new Thickness(6, 4, 6, 4), FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
    readonly ComboBox _filter = new() { Width = 170, Margin = new Thickness(6, 2, 6, 2) };
    List<CheckRow> _all = new();

    static readonly string[] Filters = { "Të gjitha", "Nuk kalojnë", "Pa armim", "Kalojnë" };

    public CheckView()
    {
        foreach (var f in Filters) _filter.Items.Add(f);
        _filter.SelectedIndex = 0;
        _filter.SelectionChanged += (_, _) => { try { Apply(); } catch (System.Exception ex) { VkLog.Write("PALETA-FILTRI", ex); } };

        void Col(string head, string path, double w, bool wrap = false)
        {
            var c = new DataGridTextColumn { Header = head, Binding = new Binding(path), Width = new DataGridLength(w) };
            if (wrap) c.ElementStyle = new Style(typeof(TextBlock)) { Setters = { new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap) } };
            _grid.Columns.Add(c);
        }
        Col("Statusi", nameof(CheckRow.Statusi), 85);
        Col("Elementi", nameof(CheckRow.Elementi), 65);
        Col("Marka", nameof(CheckRow.Marka), 55);
        Col("Akset", nameof(CheckRow.Akset), 90);
        Col("Kati", nameof(CheckRow.Kati), 80);
        Col("Seksioni", nameof(CheckRow.Seksioni), 60);
        Col("Vendosur", nameof(CheckRow.Vendosur), 190, true);
        Col("As,nev", nameof(CheckRow.AsNev), 55);
        Col("As,vend", nameof(CheckRow.AsVend), 60);
        Col("Duhet", nameof(CheckRow.Duhet), 260, true);
        Col("Burimi", nameof(CheckRow.Burimi), 55);

        // ngjyra e rreshtit sipas statusit
        var rs = new Style(typeof(DataGridRow));
        foreach (var (st, c) in new[] { (Status.Ok, Color.FromRgb(225, 244, 228)), (Status.Fail, Color.FromRgb(250, 222, 222)), (Status.NoRebar, Color.FromRgb(253, 239, 214)) })
        {
            var tr = new DataTrigger { Binding = new Binding(nameof(CheckRow.Status)), Value = st };
            tr.Setters.Add(new Setter(BackgroundProperty, new SolidColorBrush(c)));
            rs.Triggers.Add(tr);
        }
        _grid.RowStyle = rs;

        // detajet: kontrollet një për rresht
        var fe = new FrameworkElementFactory(typeof(TextBlock));
        fe.SetBinding(TextBlock.TextProperty, new Binding(nameof(CheckRow.Detajet)));
        fe.SetValue(TextBlock.MarginProperty, new Thickness(24, 4, 4, 6));
        fe.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Consolas"));
        _grid.RowDetailsTemplate = new DataTemplate { VisualTree = fe };
        _grid.MouseDoubleClick += (_, _) =>
        {
            try { if (_grid.SelectedItem is CheckRow r) CheckPalette.OnOpen?.Invoke(r.Source); }
            catch (System.Exception ex) { VkLog.Write("PALETA-KLIKIMI", ex); }
        };

        var top = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_filter, Dock.Right);
        top.Children.Add(_filter);
        top.Children.Add(_sum);
        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        root.Children.Add(_grid);
        Content = root;
    }

    public void Set(List<ElementCheck> list, string title)
    {
        _all = list.Select(CheckRow.From).ToList();
        _sum.Text = $"{title}:  {list.Count(x => x.Status == Status.Ok)} kalojnë  ·  {list.Count(x => x.Status == Status.Fail)} nuk kalojnë  ·  " +
                    $"{list.Count(x => x.Status == Status.NoRebar)} pa armim  (nga {list.Count})";
        Apply();
    }

    void Apply()
    {
        IEnumerable<CheckRow> rows = _all;
        rows = _filter.SelectedIndex switch
        {
            1 => rows.Where(r => r.Status == Status.Fail),
            2 => rows.Where(r => r.Status == Status.NoRebar),
            3 => rows.Where(r => r.Status == Status.Ok),
            _ => rows,
        };
        // së pari ato që nuk kalojnë
        _grid.ItemsSource = rows.OrderBy(r => r.Status switch { Status.Fail => 0, Status.NoRebar => 1, _ => 2 }).ToList();
    }
}
