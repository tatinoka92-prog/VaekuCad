using System.Windows;
using Vk.Core.Drawing;

namespace Vk.Ui;

/// <summary>
/// Lidhjet e dritareve me programin që i mban: pluginu i AutoCAD-it ose VAEKU struct. Dritaret nuk dinë asgjë për AutoCAD-in;
/// gjithçka që i përket atij kalon nga këtu.
/// </summary>
public static class Host
{
    /// <summary>"AutoCAD" (pluginu) ose "VAEKU struct".</summary>
    public static string Name { get; set; } = "AutoCAD";

    /// <summary>Hap dritaren pa e bllokuar programin (AutoCAD: ShowModelessWindow).</summary>
    public static Action<Window> ShowModeless { get; set; } = w => w.Show();

    /// <summary>Drita e parë lart djathtas: te pluginu Claude, te VAEKU struct AutoCAD-i. Thirret çdo 2 s: duhet të jetë e shpejtë.</summary>
    public static Func<(bool On, string Text, string Tip)> Link { get; set; } = () => (false, "", "");

    /// <summary>Drita e Claude-it / ChatGPT-së te VAEKU struct; null te pluginu (atje <see cref="Link"/> është vetë Claude).</summary>
    public static Func<(bool On, string Text, string Tip)>? Claude { get; set; }

    /// <summary>Klikimi mbi dritat hap dritaren "Lidhjet"; null = dritat vetëm tregojnë.</summary>
    public static Action? OpenLinks { get; set; }

    /// <summary>
    /// Pas "Ruaj" te një dritare: projekti shkon edhe te skedari i tij .vaeku, kur ka. Thirret në sfond; kthen pse nuk u ruajt, ose null.
    /// Null = ky program nuk ka skedarë projekti (pluginu ruan pranë burimit).
    /// </summary>
    public static Func<string?>? SaveDoc { get; set; }

    /// <summary>Një dritare e mbylli ruajtjen: ndryshimet e saj nuk janë më "në punë" (për ruajtjen automatike).</summary>
    public static Action? Saved { get; set; }

    /// <summary>Menuja "Skedari" te koka e çdo dritareje (Hap, Ruaj, Ruaj si …); null = butoni nuk shfaqet.</summary>
    public static Action<System.Windows.Controls.Button>? FileMenu { get; set; }

    /// <summary>Tastet e menusë "Skedari" nga çdo dritare: "hap", "ruaj", "ruaj si".</summary>
    public static Action<string, Window>? FileKey { get; set; }

    /// <summary>
    /// Kartat "Nisja e projektit" te hapi 1: "bosh", "revit" ose "vaeku" (si një objekt i mëparshëm). Null = ky program nuk krijon projekte (pluginu).
    /// </summary>
    public static Action<string>? NewProject { get; set; }

    /// <summary>Windows-i po mbyllet: asnjë dritare nuk pyet, sepse puna është ruajtur për rikuperim.</summary>
    public static bool Ending { get; set; }

    /// <summary>Program më vete (VAEKU struct): fletët dalin në skedar dhe AutoCAD-i është me dëshirë.</summary>
    public static bool Standalone => Name != "AutoCAD";

    /// <summary>Si ngarkohet projekti në këtë program (për mesazhet).</summary>
    public static string LoadHint { get; set; } = "VKIMPORT / VKMIDAS";

    /// <summary>
    /// Design → AutoCAD: lloji (kolona/mur), markat (null = të gjitha), layout për çdo fletë. Kthen tekstin për shiritin poshtë.
    /// </summary>
    public static Func<string, IReadOnlyCollection<string>?, bool, Task<string>>? Design { get; set; }

    /// <summary>
    /// Eksporti i fletëve në skedar (DWG, DXF, PDF): lloji, markat (null = të gjitha), dritarja. Null = butoni nuk shfaqet
    /// (në AutoCAD fletët dalin në vizatim).
    /// </summary>
    public static Func<Window, string, IReadOnlyCollection<string>?, Task<string>>? ExportSheets { get; set; }

    /// <summary>Ruan modelin 3D si IFC4: dritarja, projekti, rregullat, emri i propozuar i skedarit. Null = ky program nuk shkruan IFC.</summary>
    public static Func<Window, Vk.Core.VkProject, Vk.Core.Rules.Urim, string, Task<string>>? SaveIfc { get; set; }

    /// <summary>Zgjedh dhe lexon planin e arkitektit (DWG, DXF) për sfond: vizatimi (null = u anulua ose nuk lexohet) dhe teksti për shiritin poshtë.</summary>
    public static Func<Window, Task<(Vk.Core.Edit.UnderDrawing? Drawing, string Text)>>? ReadUnder { get; set; }

    /// <summary>Vizaton në AutoCAD paketa të ndërtuara (biblioteka K-BIB); e dyta = layout për çdo fletë. Kthen tekstin për shiritin poshtë.</summary>
    public static Func<SheetPack, bool, Task<string>>? DrawPack { get; set; }

    /// <summary>
    /// Ruan në skedar një paketë që ndërtohet në sfond: dritarja, emri i skedarit pa prapashtesë, formati (dwg, dxf, pdf), ndërtimi.
    /// Null = ky program nuk shkruan skedarë (në AutoCAD fletët dalin në vizatim).
    /// </summary>
    public static Func<Window, string, string, Func<SheetPack>, Task<string>>? SavePack { get; set; }
}
