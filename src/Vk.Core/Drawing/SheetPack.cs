using System.Text;

namespace Vk.Core.Drawing;

/// <summary>
/// Rreshtat e fletëve në model space të AutoCAD-it (dhe në DXF): çdo lloj fletësh në rreshtin e vet, që një rivizatim të mos
/// prekë llojet e tjera. Brenda rreshtit fletët vijnë njëra pas tjetrës me 50 mm hapësirë.
/// </summary>
public static class SheetRows
{
    public const double Columns = 0, Walls = 1400, Beams = 2800, Plans = 4200, Slabs = 5600,
                        Stairs = 7000, Ramps = 8000, Pools = 9000, Joists = 10000, Rules = 11000, Library = 12000, Cutting = 13000, Cover = 14000, SettingOut = 15000, Digs = 16000, Sections = 17200, Details = 18400;
    public const double Gap = 50;

    /// <summary>Rreshti sipas prefiksit të kodit (K-K-, K-M- …); i panjohuri bie mbi të gjithë.</summary>
    public static double Of(string prefix) => prefix.ToUpperInvariant() switch
    {
        "K-K-" => Columns,
        "K-RR-" => Rules,
        "K-M-" => Walls,
        "K-B-" => Beams,
        "K-SP-" => Plans,
        "K-KP-" => SettingOut,
        "K-GR-" => Digs,
        "K-PO-" => Sections,
        "K-D-" => Details,
        "K-S-" or "K-TH-" => Slabs,
        "K-SH-" => Stairs,
        "K-RA-" => Ramps,
        "K-PI-" => Pools,
        "K-ST-" => Joists,
        "K-BIB-" => Library,
        "K-PR-" => Cutting,
        "K-0" => Cover,
        _ => 20000,
    };
}

/// <summary>Një fletë e ndërtuar plotësisht (korniza + përmbajtja), me vendin e saj në model space.</summary>
public sealed class PackSheet
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string Key { get; set; } = "";
    public SheetFormat Format { get; set; } = Formats.A2;
    public string Scales { get; set; } = "";
    /// <summary>Këndi poshtë-majtas i fletës në model space (mm letre).</summary>
    public P2 Origin { get; set; }
    public Drawing Drawing { get; set; } = new();
    public List<string> Owners { get; } = new();
    public List<string> Warnings { get; } = new();
}

/// <summary>
/// Paketa e fletëve të gatshme: VAEKU struct i ndërton dhe ia dërgon pluginit në AutoCAD (ose i shkruan në DXF/PDF).
/// Pluginu nuk llogarit asgjë: vetëm i vizaton, ku i thotë paketa. Ruhet si skedar binar (i shpejtë, pa humbje).
/// </summary>
public sealed class SheetPack
{
    /// <summary>Prefiksi i kodeve (K-K-, K-M- …): pa <see cref="Partial"/> fshihen të gjitha fletët me këtë prefiks para vizatimit.</summary>
    public string Prefix { get; set; } = "";
    public double RowY { get; set; }
    /// <summary>Vetëm disa fletë: fshihen dhe rivizatohen vetëm ato (të tjerat në vizatim nuk preken).</summary>
    public bool Partial { get; set; }
    public List<PackSheet> Sheets { get; } = new();
    /// <summary>Fletët që nuk u ndërtuan (gabim në llogaritje): mesazhi për përdoruesin.</summary>
    public List<string> Errors { get; } = new();

    /// <summary>
    /// Ndërton fletët e zgjedhura (<paramref name="only"/> = çelësat ose markat; null = të gjitha) dhe i vendos në rreshtin e tyre,
    /// në të njëjtin vend si te vizatimi i plotë. Një fletë që dështon nuk ndal të tjerat: shënohet te <see cref="Errors"/>.
    /// </summary>
    /// <param name="failed">Thirret me kodin e fletës dhe gabimin e plotë (për log-un me rreshtat e kodit).</param>
    public static SheetPack Make(IReadOnlyList<Sheet> sheets, string prefix, ProjectInfo info, double? y = null, double x0 = 0,
                                 ICollection<string>? only = null, Action<string, Exception>? failed = null)
    {
        var p = new SheetPack { Prefix = prefix, RowY = y ?? SheetRows.Of(prefix), Partial = only is not null };
        double x = x0;
        foreach (var s in sheets)
        {
            var o = new P2(x, p.RowY);
            x += s.Format.W + SheetRows.Gap;
            if (only is not null && !s.OwnedBy(only)) continue;
            Drawing d;
            try { d = s.Build(info); }
            catch (Exception ex)
            {
                failed?.Invoke(s.Code, ex);
                p.Errors.Add($"fleta {s.Code} ({s.Title}) nuk u ndërtua: {ex.GetBaseException().Message}");
                continue;
            }
            var ps = new PackSheet { Code = s.Code, Title = s.Title, Key = s.Key, Format = s.Format, Scales = s.Scales, Origin = o, Drawing = d };
            ps.Owners.AddRange(s.Owners);
            ps.Warnings.AddRange(s.Warnings);
            p.Sheets.Add(ps);
        }
        return p;
    }

    // ------------------------------------------------------------------ skedari

    const string Magic = "VKPACK";
    const int Version = 3;

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        using (var f = File.Create(tmp)) Write(f);
        File.Move(tmp, path, true);
    }

    public static SheetPack Load(string path)
    {
        using var f = File.OpenRead(path);
        return Read(f);
    }

    public void Write(Stream s)
    {
        using var w = new BinaryWriter(s, Encoding.UTF8, leaveOpen: true);
        // version 2 vetëm kur ka kuota me shkrim tjetër, 3 kur ka kuota me tekst të ngritur: paketat e zakonshme lexohen edhe nga pluginet e vjetra
        int ver = Sheets.Any(x => x.Drawing.Items.Any(i => i is Dim { Lift: > 0 })) ? Version
                : Sheets.Any(x => x.Drawing.Items.Any(i => i is Dim d && Math.Abs(d.TextH - 1.8) > 1e-6)) ? 2 : 1;
        w.Write(Magic); w.Write(ver);
        w.Write(Prefix); w.Write(RowY); w.Write(Partial);
        Strings(w, Errors);
        w.Write(Sheets.Count);
        foreach (var ps in Sheets)
        {
            w.Write(ps.Code); w.Write(ps.Title); w.Write(ps.Key); w.Write(ps.Scales);
            w.Write(ps.Format.Name); w.Write(ps.Format.W); w.Write(ps.Format.H);
            Pt(w, ps.Origin);
            Strings(w, ps.Owners); Strings(w, ps.Warnings);
            w.Write(ps.Drawing.Name);
            w.Write(ps.Drawing.Items.Count);
            foreach (var it in ps.Drawing.Items) WritePrim(w, it, ver);
        }
    }

    public static SheetPack Read(Stream s)
    {
        using var r = new BinaryReader(s, Encoding.UTF8, leaveOpen: true);
        if (r.ReadString() != Magic) throw new InvalidDataException("Nuk është paketë fletësh VAEKU.");
        int v = r.ReadInt32();
        if (v > Version) throw new InvalidDataException($"Paketa është nga një version më i ri ({v}); përditëso pluginin.");
        var p = new SheetPack { Prefix = r.ReadString(), RowY = r.ReadDouble(), Partial = r.ReadBoolean() };
        p.Errors.AddRange(ReadStrings(r));
        int n = r.ReadInt32();
        for (int i = 0; i < n; i++)
        {
            var ps = new PackSheet { Code = r.ReadString(), Title = r.ReadString(), Key = r.ReadString(), Scales = r.ReadString() };
            ps.Format = new SheetFormat(r.ReadString(), r.ReadDouble(), r.ReadDouble());
            ps.Origin = ReadPt(r);
            ps.Owners.AddRange(ReadStrings(r)); ps.Warnings.AddRange(ReadStrings(r));
            ps.Drawing = new Drawing(r.ReadString());
            int m = r.ReadInt32();
            ps.Drawing.Items.Capacity = m;
            for (int k = 0; k < m; k++) ps.Drawing.Items.Add(ReadPrim(r, v));
            p.Sheets.Add(ps);
        }
        return p;
    }

    static void Strings(BinaryWriter w, List<string> l) { w.Write(l.Count); foreach (var x in l) w.Write(x); }
    static IEnumerable<string> ReadStrings(BinaryReader r) { int n = r.ReadInt32(); var l = new List<string>(n); for (int i = 0; i < n; i++) l.Add(r.ReadString()); return l; }
    static void Pt(BinaryWriter w, P2 p) { w.Write(p.X); w.Write(p.Y); }
    static P2 ReadPt(BinaryReader r) => new(r.ReadDouble(), r.ReadDouble());
    static void Pts(BinaryWriter w, IReadOnlyList<P2> l) { w.Write(l.Count); foreach (var p in l) Pt(w, p); }
    static List<P2> ReadPts(BinaryReader r) { int n = r.ReadInt32(); var l = new List<P2>(n); for (int i = 0; i < n; i++) l.Add(ReadPt(r)); return l; }
    static void Opt(BinaryWriter w, string? s) { w.Write(s is not null); if (s is not null) w.Write(s); }
    static string? ReadOpt(BinaryReader r) => r.ReadBoolean() ? r.ReadString() : null;

    /// <summary>Një vizatim i vetëm (detajet e ruajtura nga përdoruesi).</summary>
    internal static void WriteDrawing(Stream s, Drawing d) { using var w = new BinaryWriter(s, Encoding.UTF8, leaveOpen: true); w.Write(Version); w.Write(d.Items.Count); foreach (var it in d.Items) WritePrim(w, it, Version); }
    internal static Drawing ReadDrawing(Stream s)
    {
        using var r = new BinaryReader(s, Encoding.UTF8, leaveOpen: true); int v = r.ReadInt32(); if (v > Version) throw new InvalidDataException("Detaji është nga një version më i ri i programit."); int n = r.ReadInt32(); var d = new Drawing("detaj"); for (int i = 0; i < n; i++) d.Items.Add(ReadPrim(r, v)); return d;
    }

    static void WritePrim(BinaryWriter w, Prim it, int ver)
    {
        byte t = it switch { Line => 1, PLine => 2, Circle => 3, Text => 4, Dim => 5, Hatch => 6, _ => 0 };
        if (t == 0) throw new NotSupportedException("Element vizatimi i panjohur: " + it.GetType().Name);
        w.Write(t); w.Write(it.Layer); Opt(w, it.Ref); Opt(w, it.Blk);
        switch (it)
        {
            case Line l: Pt(w, l.A); Pt(w, l.B); break;
            case PLine pl: Pts(w, pl.Pts); w.Write(pl.Closed); w.Write(pl.Width); break;
            case Circle c: Pt(w, c.C); w.Write(c.R); w.Write(c.Fill); break;
            case Text x: Pt(w, x.At); w.Write(x.H); w.Write(x.S); w.Write((byte)x.Ha); w.Write((byte)x.Va); w.Write(x.Rot); w.Write(x.Bold); break;
            case Dim d: Pt(w, d.A); Pt(w, d.B); w.Write(d.Off); w.Write(d.Scale); Opt(w, d.Override); w.Write(d.Shift); if (ver >= 2) w.Write(d.TextH); if (ver >= 3) w.Write(d.Lift); break;
            case Hatch h:
                Pts(w, h.Boundary); w.Write(h.Pattern); w.Write(h.PatScale);
                w.Write(h.Holes.Count); foreach (var hole in h.Holes) Pts(w, hole);
                break;
        }
    }

    static Prim ReadPrim(BinaryReader r, int ver)
    {
        byte t = r.ReadByte();
        string layer = r.ReadString(); var rf = ReadOpt(r); var blk = ReadOpt(r);
        Prim p = t switch
        {
            1 => new Line(ReadPt(r), ReadPt(r), layer),
            2 => new PLine(ReadPts(r), r.ReadBoolean(), layer, r.ReadDouble()),
            3 => new Circle(ReadPt(r), r.ReadDouble(), layer, r.ReadBoolean()),
            4 => new Text(ReadPt(r), r.ReadDouble(), r.ReadString(), layer, (HA)r.ReadByte(), (VA)r.ReadByte(), r.ReadDouble(), r.ReadBoolean()),
            5 => ReadDim(r, layer, ver),
            6 => ReadHatch(r, layer),
            _ => throw new InvalidDataException($"Element vizatimi i panjohur në paketë ({t})."),
        };
        return p with { Ref = rf, Blk = blk };
    }

    static Dim ReadDim(BinaryReader r, string layer, int ver)
    {
        var a = ReadPt(r); var b = ReadPt(r); double off = r.ReadDouble(), sc = r.ReadDouble(); var ov = ReadOpt(r);
        return new Dim(a, b, off, sc, layer, ov) { Shift = r.ReadDouble(), TextH = ver >= 2 ? r.ReadDouble() : 1.8, Lift = ver >= 3 ? r.ReadDouble() : 0 };
    }

    static Hatch ReadHatch(BinaryReader r, string layer)
    {
        var bd = ReadPts(r); var pat = r.ReadString(); double ps = r.ReadDouble();
        int n = r.ReadInt32(); var holes = new List<IReadOnlyList<P2>>(n);
        for (int i = 0; i < n; i++) holes.Add(ReadPts(r));
        return new Hatch(bd, layer, pat, ps) { Holes = holes };
    }
}
