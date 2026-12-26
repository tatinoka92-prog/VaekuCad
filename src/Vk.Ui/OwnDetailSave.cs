using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vk.Core.Details;
using Vk.Core.Drawing;

namespace Vk.Ui;

/// <summary>"+ Ruaj një detaj timin nga fleta": emri dhe shkalla, pastaj blloqet e zgjedhura ruhen te biblioteka e kompjuterit.</summary>
sealed class OwnDetailSave : Window
{
    readonly TextBox _name = new() { Width = 300, Height = 26, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(4, 0, 4, 0) }; readonly ComboBox _scale = Ui.Combo(110);

    /// <summary>Pyet emrin dhe e ruan; null = u la.</summary>
    public static OwnDetail? Ask(Window owner, Sheet s, IReadOnlyList<string> blocks, DetailLibraryPane lib)
    {
        var w = new OwnDetailSave(s, blocks) { Owner = owner }; if (w.ShowDialog() != true || OwnDetail.From(s, blocks, w._name.Text.Trim(), w._scale.SelectedItem as string is { } q && q != "pa shkallë" ? q : "") is not { } o) return null; o.Save(DetailLibraryPane.OwnDir); lib.Saved(); return o;
    }

    OwnDetailSave(Sheet s, IReadOnlyList<string> blocks)
    {
        Title = "Detaj i ri te biblioteka"; Ui.Theme(this); SizeToContent = SizeToContent.WidthAndHeight; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.B(Ui.Paper); FontFamily = new FontFamily("Segoe UI"); ShowInTaskbar = false; var p = new StackPanel { Margin = new Thickness(16, 14, 16, 14) }; Content = p;
        p.Children.Add(Ui.T($"{blocks.Count} {(blocks.Count == 1 ? "vizatim" : "vizatime")} nga {s.Code}. Del siç është, në shkallën e vet.", 12, false, Ui.Sub, new Thickness(0, 0, 0, 8))); AutomationProperties.SetAutomationId(_name, "detajiImEmri"); var d = Session.SheetOpt.DetailAt(blocks[0]); _name.Text = d is not null ? d.Title ?? Session.SheetOpt.EntryOf(d.Detail)?.Name ?? "" : SheetOptions.BlockName(blocks[0]); p.Children.Add(Ui.Row("Emri", _name, null, 70));
        // shkalla: ajo e shkruar te vizatimi, përndryshe një nga ato të fletës
        var said = s.Content.Items.OfType<Vk.Core.Drawing.Text>().Where(t => t.Blk is { } b && blocks.Contains(b, StringComparer.OrdinalIgnoreCase)).Select(t => System.Text.RegularExpressions.Regex.Match(t.S, @"1:\d+").Value).FirstOrDefault(x => x.Length > 0); foreach (var x in s.Scales.Split(", ", StringSplitOptions.RemoveEmptyEntries).Append(said ?? "").Where(x => x.Length > 0).Distinct().Append("pa shkallë")) _scale.Items.Add(x); _scale.SelectedItem = said ?? _scale.Items[0]; p.Children.Add(Ui.Row("Shkalla", _scale, null, 70));
        var b2 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) }; var no = Ui.Flat("Anulo"); no.IsCancel = true; var ok = Ui.Flat("Ruaje", primary: true); ok.IsDefault = true; AutomationProperties.SetAutomationId(ok, "detajiImRuaj"); ok.Click += (_, _) => { if (_name.Text.Trim().Length == 0) { _name.Focus(); return; } DialogResult = true; }; b2.Children.Add(no); b2.Children.Add(ok); p.Children.Add(b2); Loaded += (_, _) => { _name.Focus(); _name.SelectAll(); };
    }
}
