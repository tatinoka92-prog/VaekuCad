using Vk.Core.Rules;

namespace Vk.Core.Library;

/// <summary>Fushat që përsëriten te modelet (materialet, Ø, mbulesa) dhe shkrimi i numrave.</summary>
static class In
{
    public static LibInput Mm(string key, string label, double v, double min, double max, double step = 50, string tip = "") =>
        new(key, label, "mm", v, min, max, step) { Tip = tip };
    public static LibInput Kn(string key, string label, double v, double max, double step = 10, string tip = "") => new(key, label, "kN", v, 0, max, step) { Tip = tip };
    public static LibInput KnM(string key, string label, double v, double max, double step = 5, string tip = "") => new(key, label, "kNm", v, 0, max, step) { Tip = tip };
    public static LibInput N(string key, string label, int v, int min, int max, string tip = "") => new(key, label, "copë", v, min, max, 1) { Tip = tip };
    public static LibInput Dia(string key, string label, int v, params int[] list) =>
        new(key, label, "", v, list.Min(), list.Max(), 1) { Options = list.Select(d => ($"Ø{d}", (double)d)).ToList() };
    public static LibInput Pick(string key, string label, double v, params (string, double)[] list) =>
        new(key, label, "", v, list.Min(x => x.Item2), list.Max(x => x.Item2), 1) { Options = list };
    public static LibInput Long(int v = 20, string label = "Ø gjatësores") => Dia("dia", label, v, 12, 14, 16, 18, 20, 22, 25, 28, 32);
    public static LibInput St(int v = 8) => Dia("dst", "Ø stafës", v, 6, 8, 10, 12);
    public static LibInput Cover(double v = 30) => Mm("c", "Mbulesa e stafës c", v, 15, 90, 5);
    public static LibInput Conc(double v = 30) => Pick("fck", "Betoni", v, ("C20/25", 20), ("C25/30", 25), ("C30/37", 30), ("C35/45", 35), ("C40/50", 40), ("C45/55", 45), ("C50/60", 50));
    public static LibInput Cls() => Pick("dc", "Klasa EC8", 0, ("DCM", 0), ("DCH", 1));
    public static LibInput S() => Mm("s", "Hapi i zonës kritike", 0, 0, 300, 25, "0 = e zgjedh programi; një vlerë tjetër kontrollohet");

    public static Urim RulesOf(LibValues v)
    {
        var r = new Urim { Steel = "B500C" };
        double fck = v.Has("fck") ? v["fck"] : 30;
        r.Concrete = fck switch { 20 => "C20/25", 25 => "C25/30", 35 => "C35/45", 40 => "C40/50", 45 => "C45/55", 50 => "C50/60", _ => "C30/37" };
        if (v.Has("dc")) r.Class = v["dc"] > 0.5 ? Ductility.DCH : Ductility.DCM;
        if (v.Has("dst")) r.StirrupDia = v.Int("dst");
        return r;
    }

    public static string F(double x, string f = "0.##") => Num.F(x, f);
    /// <summary>mm si cm: 175 → "17.5".</summary>
    public static string Cm(double mm) => Num.F(mm / 10, "0.#");
}
