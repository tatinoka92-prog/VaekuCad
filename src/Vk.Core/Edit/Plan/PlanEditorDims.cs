using Vk.Core.Drawing;

namespace Vk.Core.Edit;

/// <summary>
/// Mjeti "Kuotë": klikohet elementi (ose disa: kolona, mure, trarë, akse) dhe kuota del vetë, gjithmonë paralele me të parin. Vendi i mausit
/// tregon anën dhe drejtimin: anash elementit matet gjatësia, te koka e tij matet gjerësia. Klikimi në vend të lirë ose mbi soletë e vendos.
/// </summary>
public sealed partial class PlanEditor
{
    /// <summary>Elementet dhe akset ("aks:…") që do maten; i pari jep drejtimin.</summary>
    public List<string> DimEls { get; } = new();
    /// <summary>Drejtimi me dorë (Tab); null = sipas vendit të mausit.</summary>
    public bool? DimAcross { get; private set; }
    public DimPoints DimPoints { get => _dimPoints; set { _dimPoints = value; Update(); } }
    DimPoints _dimPoints;
    /// <summary>Kuota që vendoset nëse klikohet tani.</summary>
    public PlanDim? DimDraft { get; private set; }
    /// <summary>Një kuotë u shtua, ndryshoi ose u hoq.</summary>
    public event Action? DimsChanged;

    /// <summary>Nis mjetin me elementet e zgjedhura, kur ka.</summary>
    public void StartDim() { var from = Selected.Where(e => !e.Plate || Sel.Count == 1).Select(e => e.Id).ToList(); SetTool(PlanTool.Dim); DimEls.Clear(); DimEls.AddRange(from); DimAcross = null; Update(); }

    void NoDim() { DimEls.Clear(); DimAcross = null; DimDraft = null; }

    /// <summary>Elementi nën pikë: kolona, muri dhe trau para aksit, soleta në fund; ç'mbaron nën këtë kat (muri i bazamentit) vjen pas traut.</summary>
    public string? DimUnder(P2 q, double tol)
    {
        var l = Lv.At(q, tol * 0.4); if ((l.FirstOrDefault(e => !e.Plate && !e.Below) ?? l.FirstOrDefault(e => !e.Plate)) is { } e0) return e0.Id;
        if (GridAt(q, tol * 0.6) is { C: null } g) return PlanDim.AxisPrefix + PlanNotes.AxisKey(g); return l.FirstOrDefault()?.Id;
    }
    bool DimPlate(string id) => Lv.Get(id) is { Plate: true };

    void DimClick(double tol)
    {
        var hit = DimUnder(_raw, tol); Message = "";
        if (DimEls.Count == 0) { if (hit is null) { Message = "Kuota: kliko një element ose një aks"; return; } DimEls.Add(hit); return; }
        if (hit is not null && !DimPlate(hit)) { if (!DimEls.Remove(hit)) DimEls.Add(hit); if (DimEls.Count == 0) DimAcross = null; return; }
        DimPut();
    }

    /// <summary>Vendos kuotën aty ku është; mjeti pret elementin tjetër.</summary>
    public bool DimPut()
    {
        if (DimDraft is not { } d) { Message = DimEls.Count == 0 ? "Kuota: kliko një element ose një aks" : "Kuota: këtu nuk ka çfarë të matet; Tab kthen drejtimin"; return false; }
        NoDim(); return AddDim(d);
    }

    public bool AddDim(PlanDim d)
    {
        if (d.Level.Length == 0) d.Level = Level.Id; if (PlanSheet.Measure(S.Live, Floor, d) is not { } l) { Message = "Kuota: këto elemente nuk maten në këtë drejtim"; return false; }
        d.Id = S.Notes.NextDim(); EditDims(n => n.Dims.Add(d), $"+ kuotë {DimText(l)}"); return true;
    }

    public static string DimText(DimLine l) => string.Join(" + ", l.At.Skip(1).Zip(l.At, (b, a) => Num.Cm(b - a)).Take(6)) + (l.At.Count > 7 ? " …" : "") + " cm";

    /// <summary>Ndryshon kuotat e përdoruesit si një veprim që zbrapset.</summary>
    public void EditDims(Action<PlanNotes> f, string message = "") { S.EditNotes(f); Message = message; DimsChanged?.Invoke(); Changed?.Invoke(); }

    /// <summary>Tab: përgjatë elementit ↔ tërthor.</summary>
    public void DimTurn() { if (DimEls.Count == 0) return; DimAcross = !(DimDraft?.Across ?? DimAcross ?? false); Update(); }

    void DimGhost(P2 q)
    {
        DimDraft = null; if (DimEls.Count == 0) return; var d = new PlanDim { Level = Level.Id, Els = DimEls.ToList(), Points = DimPoints }; string first = DimEls[0];
        var ax = PlanSheet.AxisOf(S.Live, first); if (ax is null) { d.Angle = PlateAngle(first, q); ax = new P2(1, 0).Rot(d.Angle * Math.PI / 180).Canon; }
        P2 u = ax.Value, n = u.Perp; bool axis = first.StartsWith(PlanDim.AxisPrefix, StringComparison.Ordinal);
        var boxes = DimEls.Select(id => PlanSheet.Shown(S.Live, Floor, id)).OfType<List<P2>>().ToList(); if (!axis && boxes.Count == 0) return;
        if (!axis) d.Across = DimAcross ?? Auto(); d.Off = 1; if (PlanSheet.Measure(S.Live, Floor, d) is not { } l) return;
        double c = l.Row - 1; d.Off = Math.Round((q.Dot(l.N) - c) / 10) * 10; DimDraft = d;

        bool Auto()
        {
            var all = boxes.SelectMany(b => b).ToList(); var mids = boxes.Select(b => Geo.BoundsOf(b).Center).ToList();
            // disa elemente: matet drejtimi ku janë të rreshtuar; një element: anash del gjatësia, te koka gjerësia
            if (mids.Count > 1) { double a = mids.Max(m => m.Dot(u)) - mids.Min(m => m.Dot(u)), b = mids.Max(m => m.Dot(n)) - mids.Min(m => m.Dot(n)); if (Math.Abs(a - b) > 50) return b > a; }
            double Out(P2 v) => Math.Max(0, Math.Max(q.Dot(v) - all.Max(p => p.Dot(v)), all.Min(p => p.Dot(v)) - q.Dot(v))); return Out(u) > Out(n);
        }
    }

    /// <summary>Drejtimi i soletës: brinja e konturës më afër mausit.</summary>
    double PlateAngle(string id, P2 q)
    {
        if (PlanSheet.Shown(S.Live, Floor, id) is not { Count: > 2 } o) return 0;
        var (a, b) = o.Select((p, i) => (p, o[(i + 1) % o.Count])).Where(s => (s.Item2 - s.p).Len > 200).DefaultIfEmpty((o[0], o[1])).MinBy(s => Geo.DistToSeg(q, s.Item1, s.Item2)); var u = (b - a).Unit.Canon; return Math.Round(Math.Atan2(u.Y, u.X) * 180 / Math.PI, 2);
    }

    string DimPrompt() => DimEls.Count == 0 ? "Kuota: kliko elementin (tra, mur, kolonë, soletë) ose aksin" : DimDraft is { } d && PlanSheet.Measure(S.Live, Floor, d) is { } l
        ? $"{DimText(l)} · kliko ku vendoset · Tab {(d.Across ? "përgjatë" : "tërthor")} · një element tjetër e zgjat" : "Kuota: kliko një element tjetër, ose Tab për drejtimin";
}
