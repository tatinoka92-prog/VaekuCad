using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>Shkrim i lirë, ose shënim me shigjetë te një element a pikë.</summary>
public enum TextKind { Free, Arrow }

/// <summary>
/// Mjeti "Shkrim": klikohet vendi (te shënimi më parë elementi), dritarja hap kutinë e shkrimit dhe teksti ruhet te shënimet e planit
/// (<see cref="PlanNotes.Texts"/>). Shkrimi nuk ngjitet te akset dhe elementet: vendoset lirisht.
/// </summary>
public sealed partial class PlanEditor
{
    /// <summary>Shkalla e planit në ekran kur vizatohet (1:100).</summary>
    public const int TextScale = 100;
    /// <summary>Shkalla e pamjes ku punohet: 1:100 te plani, ajo e fletës kur punohet mbi fletë.</summary>
    public int Scale { get; set; } = TextScale;

    public TextKind TextKind { get => _textKind; set { if (_textKind == value) return; _textKind = value; Cancel(); Track(); Update(); } }
    TextKind _textKind;
    /// <summary>Lartësia (mm letre), këndi (gradë), korniza dhe katet e shkrimit të ri.</summary>
    public double TextH { get; set; } = PlanText.H0;
    public double TextAngle { get; set; }
    public bool TextFrame { get; set; }
    public bool TextAll { get; set; }
    /// <summary>Shkrimi i vendosur që po shkruhet; ruhet me <see cref="TextEnd"/>.</summary>
    public PlanText? TextDraft { get; private set; }
    /// <summary>Pritet klikimi i elementit ku do tregojë shigjeta.</summary>
    public bool TextPick => Tool == PlanTool.Text && TextKind == TextKind.Arrow && Points.Count == 0 && TextDraft is null;
    PlanEl? _textEl;

    /// <summary>Vendi u zgjodh: dritarja hap kutinë e shkrimit.</summary>
    public event Action<PlanText>? TextAsked;
    /// <summary>Një shkrim u shtua, ndryshoi ose u hoq.</summary>
    public event Action? TextsChanged;

    /// <summary>Shkrimi që del me tekstin <paramref name="text"/> nëse klikohet te q; null kur shigjeta nuk ka ende ku të tregojë.</summary>
    public PlanText? TextAt(P2 q, string text)
    {
        if (TextPick) return null; var t = new PlanText { Level = Level.Id, All = TextAll, Text = text, H = TextH, Angle = TextAngle, Frame = TextFrame, At = q };
        if (TextKind == TextKind.Arrow && Points.Count > 0) { t.Tip = Points[0]; if (_textEl is { } e) { t.Tie(e.E); t.Dot = e.Plate; } }
        return t.Hang(q, Scale);
    }

    void TextClick(double tol)
    {
        if (TextDraft is not null) return;
        if (TextPick) { _textEl = Lv.At(_raw, tol * 0.4).FirstOrDefault(); Points.Add(_raw); return; }
        TextDraft = TextAt(_raw, ""); Points.Clear(); if (TextDraft is { } d) TextAsked?.Invoke(d);
    }

    /// <summary>Mbaron shkrimin e ri; teksti bosh e anulon.</summary>
    public bool TextEnd(string text)
    {
        if (TextDraft is not { } d) return false; var hook = d.Hook(Scale); TextDraft = null; _textEl = null; d.Text = PlanText.Clean(text);
        if (d.Text.Length == 0) { Message = ""; Update(); return false; }
        return AddText(d.Hang(hook, Scale));
    }

    /// <summary>Shton një shkrim të gatshëm.</summary>
    public bool AddText(PlanText t)
    {
        t.Text = PlanText.Clean(t.Text); if (t.Text.Length == 0) { Message = "Shkrimi është bosh"; return false; }
        t.Id = S.Notes.NextText(); if (t.Level.Length == 0) t.Level = Level.Id; EditTexts(n => n.Texts.Add(t), $"+ {TextName(t)} \"{t.Short}\""); return true;
    }

    public static string TextName(PlanText t) => t.Tip is null ? "shkrim" : "shënim";

    /// <summary>Ndryshon shkrimet si një veprim që zbrapset.</summary>
    public void EditTexts(Action<PlanNotes> f, string message = "") { S.EditNotes(f); Message = message; TextsChanged?.Invoke(); Changed?.Invoke(); }

    /// <summary>Teksti i ri i një shkrimi (çelësi "shkrim|s1"): fillimi i tij mbetet në vend; teksti bosh e fshin.</summary>
    public void SetText(string note, string text)
    {
        if (S.Notes.TextOf(note) is not { } was) return; text = PlanText.Clean(text); if (text == was.Text) return;
        EditTexts(n => { var t = n.TextOf(note)!; if (text.Length == 0) { n.Texts.Remove(t); return; } var h = t.Hook(Scale); t.Text = text; t.Hang(h, Scale); }, text.Length == 0 ? $"− {TextName(was)} \"{was.Short}\"" : $"{TextName(was)} \"{text.Split('\n')[0]}\"");
    }

    /// <summary>Shigjeta tregon te <paramref name="q"/>, te elementi që është aty; null = shkrimi bëhet i lirë.</summary>
    public void PointText(string note, P2? q, double tol = 1)
    {
        if (Pointed(note, q, tol) is not { } t) return; var el = t.El is { } id ? Lv.Get(id) : null;
        EditTexts(n => n.Texts[n.Texts.FindIndex(x => x.Key == note)] = t, q is null ? "Shkrim i lirë, pa shigjetë" : el is null ? "Shigjeta te pika" : $"Shigjeta te {S.Name(el.E)}");
    }

    /// <summary>Shkrimi si do dilte me shigjetën te <paramref name="q"/> (null = pa shigjetë), pa e ruajtur.</summary>
    public PlanText? Pointed(string note, P2? q, double tol = 1)
    {
        if (S.Notes.TextOf(note)?.Copy() is not { } t) return null; var (shift, _) = t.Follow(S.Live); t.At += shift;     // vendi i sotëm; elementi i ri nis nga zero
        var el = q is { } at ? Lv.At(at, tol).FirstOrDefault() : null; t.Tip = q is { } v ? new P2(Math.Round(v.X, 1), Math.Round(v.Y, 1)) : null; t.Tie(el?.E); t.Dot = el?.Plate == true; return t;
    }

    /// <summary>Kopje e shkrimeve, pak më poshtë; kthen çelësat e tyre.</summary>
    public List<string> CopyTexts(IEnumerable<string> notes)
    {
        var from = notes.Select(S.Notes.TextOf).OfType<PlanText>().ToList(); var made = new List<string>(); if (from.Count == 0) return made;
        EditTexts(n => { foreach (var t in from) { var c = t.Copy(); c.Id = n.NextText(); c.At += new P2(5, -8) * Scale; n.Texts.Add(c); made.Add(c.Key); } }, from.Count == 1 ? $"Kopje: \"{from[0].Short}\"" : $"{from.Count} kopje"); return made;
    }

    string TextPrompt() => TextDraft is not null ? "Shkruaj · Enter mbaron · Shift+Enter rresht i ri · Esc anulon" : TextPick ? "Shënimi: kliko elementin ose pikën ku tregon shigjeta"
        : TextKind == TextKind.Arrow ? "Shënimi: kliko ku vendoset shkrimi" : "Shkrimi: kliko ku nis rreshti i parë";
}
