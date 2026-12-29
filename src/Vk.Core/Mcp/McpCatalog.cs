using System.Text.Json.Nodes;
using Vk.Core.Edit;

namespace Vk.Core.Mcp;

/// <summary>
/// Mjetet që ura MCP i ofron Claude-it për të punuar me pluginin VAEKU brenda AutoCAD-it.
/// I njëjti katalog përdoret nga pluginu (AutoCAD) dhe nga VkMcp.exe (ura stdio).
/// </summary>
public static class McpCatalog
{
    public const string ServerName = "vaeku-autocad";
    /// <summary>Kanali lokal (named pipe) ndërmjet VkMcp.exe dhe pluginit; vetëm për përdoruesin aktual.</summary>
    public const string PipeName = "VAEKU_AutoCAD_MCP";

    public const string Instructions =
        "Bridge to the VAEKU reinforcement plugin running inside the user's AutoCAD (Albanian practice, EC2/EC8). " +
        "Typical flow: status → load_midas (or load_demo / load_files) → check → draw_columns / draw_walls / draw_beams / draw_plans / draw_setting_out / draw_slabs / draw_stairs / draw_ramps / draw_pools / draw_joists → sheet_image to look at a sheet → " +
        "set_column_rebar / set_rules to change things → draw_columns again. Results and messages are in Albanian. " +
        "Every call runs in the user's live AutoCAD drawing; draw_* replace the VAEKU sheets in model space.";

    public sealed record Tool(string Name, string Description, JsonObject Schema, bool ReadOnly = false);

    internal static JsonObject Obj(params (string Name, string Type, string Desc)[] props) => Obj(props, Array.Empty<string>());

    internal static JsonObject Obj((string Name, string Type, string Desc)[] props, string[] required)
    {
        var p = new JsonObject();
        foreach (var (n, t, d) in props) p[n] = new JsonObject { ["type"] = t, ["description"] = d };
        var o = new JsonObject { ["type"] = "object", ["properties"] = p };
        if (required.Length > 0) o["required"] = new JsonArray(required.Select(r => (JsonNode)JsonValue.Create(r)!).ToArray());
        return o;
    }

    /// <summary>Biblioteka e detajeve konstruktive: i njëjti mjet te programi dhe te plugini.</summary>
    internal static Tool Details => new("details",
        "The library of construction details (82 parametric drawings: beam-column joints, laps, boundary elements, wall corners, slab edges and openings, stairs, footings, pile heads, pit walls, waterproofing, waterstops, expansion joints…). " +
        "Every detail takes its dimensions and bars from the project (column K1, beam T3…) and is drawn again when they change. Without arguments: the groups, the ready sheets and the details already on the sheets. search = words in Albanian (\"nyje\", \"waterstop\", \"Mure\"). " +
        "id = its fields with the values it would take. A project with an excavation gets its detail sheet by itself after the K-GR sections (crown beam, anchor or strut head, slope, drainage… with the designed sizes; it follows the protection of the pit). add = codes or ready sheets (germimi, themelet, hidro, fugat, nyjet, muret, soletat, shkallet, tip) placed on sheet: \"new\" = a new detail sheet K-D (default), a sheet code (K-D-01, K-B-03) or an element mark (T3 = the sheet it is on); " +
        "the program finds a free place, chooses the smallest format of K-D sheets and numbers the details. placed = d3 changes one that is on a sheet (values, from, scale, title, dimensions, labels) or removes it with delete=true. delete_sheet = K-D-02.",
        Obj(("search", "string", "Words or a group name."), ("id", "string", "Detail code (T-01, M-09…): lists its fields."), ("add", "string", "Codes and/or ready sheets, comma separated."),
            ("sheet", "string", "Where: new, a sheet code or an element mark."), ("x", "number", "mm from the left edge of the drawing area to the detail (optional, first detail only)."), ("y", "number", "mm from the top edge of the drawing area."),
            ("placed", "string", "A detail on a sheet (d3)."), ("values", "object", "Field values by key, lengths in cm, bars as Ø16; auto = back to the project."), ("from", "object", "Which element gives the dimensions: {\"tra\":\"T3\",\"kolonë\":\"K2\"}; auto = the program picks it."),
            ("scale", "integer", "20 = 1:20; 0 = automatic."), ("title", "string", "Title of the detail, or of the new sheet when several are added."), ("dimensions", "boolean", "Show the dimensions."), ("labels", "boolean", "Show the notes."),
            ("delete", "boolean", "With placed: remove it from the sheet."), ("delete_sheet", "string", "A K-D sheet to remove with its details.")));

    public static readonly IReadOnlyList<Tool> Tools = new[]
    {
        new Tool("status",
            "Plugin and AutoCAD state: versions, active drawing, loaded project (levels, element counts, rules), drawn sheets.",
            Obj(), true),
        new Tool("load_midas",
            "Load the structural model from MIDAS Gen NX. pull=true (default) downloads it from the MIDAS instance that is open and " +
            "connected to the API (key from the remembered midas_api_tools\\.env) into raw_folder (default Documents\\VAEKU\\MIDAS\\raw); " +
            "pull=false only loads an existing raw folder. Then the plugin designs the reinforcement and checks everything.",
            Obj(("pull", "boolean", "Download from the open MIDAS first (default true)."),
                ("raw_folder", "string", "Folder for the MIDAS tables (optional)."))),
        new Tool("load_demo",
            "Load the built-in demo building (7 storeys) or, with models=true, one column of every supported column model; " +
            "with walls=true, the wall demo (lift core, shear walls with openings, two basements with retaining walls); with beams=true, " +
            "the beam demo (continuous beams over 5 spans, a cantilever, a 30x70 beam that changes depth, a hidden beam, a secondary beam on beams); " +
            "with raft=true, a 10-storey flat-slab building on a 100 cm raft with two walls (raft extras, punching, chairs, edge detail); " +
            "with piles=true, a 7-storey frame on 15 pile caps with 1, 2, 3, 4 and 6 bored piles Ø60/Ø80 down to -18.00 (pile cages, cap struts and ties); " +
            "with stairs=true, nine stairs over 3 storeys on a raft (U, single flight, in-line, L, three flights, helical, cantilever, sawtooth, transverse); " +
            "with beam_levels=true, beams at different levels and on a slope (steps at columns, a small 1:6 crank, a gable roof beam with its ridge, " +
            "a sloped beam with a kink in the span, a step in the span without a column, a step larger than the depth that splits the line); " +
            "with planted=true, a column and a wall that start on top of transfer beams (starter bars down to the bottom bars, dense stirrups, no laps under them).",
            Obj(("models", "boolean", "Column-model catalogue instead of the building."),
                ("walls", "boolean", "Wall demo instead of the building."),
                ("beams", "boolean", "Beam demo instead of the building."),
                ("raft", "boolean", "Raft demo instead of the building."),
                ("piles", "boolean", "Piles and pile caps demo instead of the building."),
                ("footings", "boolean", "Isolated, combined and eccentric (strap) footings, wall strips and tie beams demo instead of the building."),
                ("stairs", "boolean", "Every stair type (U, single, in-line, L, three flights, helical, cantilever, sawtooth, transverse) instead of the building."),
                ("beam_levels", "boolean", "Beams at different levels and sloped beams (steps, crank, gable ridge, kink, joggle) instead of the building."),
                ("planted", "boolean", "A column and a wall planted on transfer beams instead of the building."),
                ("ground_beams", "boolean", "A grillage of inverted-T foundation beams under the column rows instead of the building."),
                ("floors", "integer", "Number of storeys (default 7, models: 5, walls: 6 above ground, beams: 3, raft: 10)."))),
        new Tool("load_files",
            "Load a Revit export (vk_cad.json) and/or a MIDAS raw folder from disk.",
            Obj(("revit_json", "string", "Full path of vk_cad.json."),
                ("midas_raw", "string", "Full path of the MIDAS raw folder."))),
        new Tool("self_test",
            "Self-test of the loaded project (or the demo building when none is loaded): runs reinforcement design, the checks and " +
            "builds every sheet type (K-K, K-M, K-B, K-SP, K-S/K-TH, K-SH, K-RA, K-PI, K-ST, K-PR) on a copy without drawing anything; " +
            "returns counts per stage and, for a failure, the exception with the Vk.Core source line. Use it first when a real model crashes.",
            Obj()),
        new Tool("check",
            "Reinforcement check of the loaded project (pass / fail / no rebar and what is missing), with the failing EC2/EC8 lines.",
            Obj(("category", "string", "column, beam, wall, slab, foundation or all (default all)."),
                ("only_failing", "boolean", "Only elements that do not pass (default true)."),
                ("where", "string", "Filter: column mark (K1) or grid location (B/3)."),
                ("details", "boolean", "Include every check line, not just the failing ones.")), true),
        new Tool("draw_columns",
            "Design the columns and draw the column sheets K-K in model space (replaces the previous K-K sheets; with marks only those " +
            "columns' sheets, in their usual place, the others are left as they are). Returns the sheet list.",
            Obj(("format", "string", "Sheet format: Auto (default), A3, A2, A1, A1V, A0, A0V."),
                ("marks", "string", "Only these column marks, comma separated (K1,K3); empty = all; \"typical\" = one representative per section (the most reinforced), for design review."),
                ("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_walls",
            "Reinforce the walls and draw the wall sheets K-M in model space (replaces the previous K-M sheets): lift core with one " +
            "plan section per sheet and one elevation per wall, every other wall on its own sheet, and one typical basement-wall sheet " +
            "(section with waterproofing and insulation, typical elevation, corner, tables for all basement walls). With marks only the sheets " +
            "of those walls (a core wall draws its whole core). Returns the sheet list.",
            Obj(("marks", "string", "Only these wall marks, comma separated (MURI 1,KAFAZI 1,BAZAMENTI); empty = all."),
                ("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_beams",
            "Reinforce the beams and draw the beam sheets K-B in model space (replaces the previous K-B sheets), like Objekti D: " +
            "elevation at 1:50 with the continuous bars split every two spans and drawn step by step " +
            "below each other with their laps, top extras over the supports, stirrup zones (dense near the columns and at laps), " +
            "stirrup comb under the beam, sections 1:20, stirrup details, bar table and key plan; identical beams on several floors " +
            "share one sheet. Beams at different levels or on a slope are drawn developed along their axis with the steps, the levels at the " +
            "nodes and the slope (i = x %): small steps crank 1:6, larger steps and concave kinks split the bars (each side anchored lbd " +
            "or hooked at the far face), convex kinks bend them, stirrups stay perpendicular to the axis with closed deviation stirrups at kinks. " +
            "Layout like Objekti D: elevations on the left (at most 2 spans per row, the rest continues below), " +
            "sections and stirrup details in the middle, tables on the right; several beams per sheet when they fit without a " +
            "larger format; a beam too long for the largest format continues on the next sheet. Returns the sheet list.",
            Obj(("marks", "string", "Only these beam marks, comma separated (T1,T3); empty = all; \"typical\" = one representative per section and scheme, for design review."),
                ("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_plans",
            "Draw the structural floor plans K-SP in model space (replaces the previous K-SP sheets), like Union Bank K-KP-07 with its " +
            "exact colours: cut columns and walls orange, beams under the slab grey and dashed, slabs cream with the diamond mark and " +
            "clear spans, joist slabs with their blocks, stairs, car ramp, pool, slabs at other levels (e.g. -0.15), grids with bubbles, " +
            "outer dimension chains starting 2 m from the building, radial grids with angles in degrees and arc grids with radii. " +
            "Always 1:100 (1:150/1:200 only if A0 is not enough); identical floors become one TYPICAL plan. Every plan uses the same " +
            "sheet format and the same position, so the floors lie exactly on top of each other. Returns the sheet list.",
            Obj(("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_setting_out",
            "Draw the setting-out plan K-KP: the foundation level at 1:100 with grids and axis-to-face dimensions, and the tables of offsets " +
            "from the grids for columns, walls, footings or pile caps and every pile (numbered in the plan), plus the surveyor's points P " +
            "(X/Y KRGJSH-2010 left empty). Returns the sheet list.",
            Obj(("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_slabs",
            "Design and draw the slab and raft reinforcement sheets K-S / K-TH in model space (replaces the previous ones), plus one " +
            "A2 landscape K-TH sheet per lift-pit type (U-X/U-Y top and bottom, closed loops in the pit walls, longitudinals, chairs, " +
            "divider wall for adjacent lifts, plan 1:50 and sections 1:25), on top of " +
            "the structural plans K-SP at 1:100: one sheet per floor, layer (bottom/top mesh) and direction (X/Y); panels found between " +
            "beams and walls, one-way/two-way/cantilever moments (EC2), required steel from MIDAS when larger, meshes beam to beam with " +
            "legs, laps and staggered splices for runs over 12 m, top extras over continuous supports, trimming bars around openings, " +
            "variable-length positions (L=var) on organic shapes. Flat slabs on columns get column/middle strips (EC2 Annex I), top extras " +
            "over every column, integrity bars and the punching check with headed-stud rails when needed; column capitals and drop panels " +
            "(from the column below) are drawn hidden with KPn tags, checked inside/outside the head (EC2 6.4.2(8)-(12)), get a drop-panel " +
            "bottom mesh and a 1:25 section detail; transfer slabs (columns with " +
            "no column below) get 0.1% Ac meshes, bottom bands under the transferred columns and the band shear check. The raft is designed as " +
            "an inverted flat slab under the net soil pressure q = max(100 kN/m², ΣN/A): equal top and bottom meshes, bottom extras under " +
            "columns and walls, punching under every column with the soil reaction inside the perimeter (EC2 6.4.4(2)), chairs (one per m²) " +
            "in the bar table and a 1:20 raft-edge detail (lean concrete, waterproofing, U bars, chair, edge wall starters). Piles (columns/foundations " +
            "named PILOT/PILE or columns below the lowest level) and their caps get K-TH sheets too: pile cages per EC2 9.8.5 / EN 1536 " +
            "(As,min table 9.6N, ≥ 6 bars, spiral dense over 2D at the head, equal cage pieces ≤ 12 m with laps, rings, spacers, sonic tubes, " +
            "NRd with the reduced diameter), elevation 1:50 and section 1:20 per pile type; caps as struts and ties (θ ≥ 40°, nodes, shear " +
            "at the column face) with bottom bands over the pile lines, U meshes and side loops, plan 1:25 and sections a-a/b-b per cap type. " +
            "Isolated, combined and eccentric footings (THn) and wall strips (TSn) get A2 landscape K-TH sheets: soil pressure with the EC7 " +
            "effective area, bending 0.15c inside the column face, one-way shear, punching on the clipped control perimeter, U meshes, column " +
            "starters with the compressive anchorage check, strap beams for footings on the boundary (R = N·l/(l − e)), plan and sections 1:25 " +
            "per type with tie stubs; tie beams at foundation level (TL marks) get ρ ≥ 0.4% and the EC8 tie force on the K-B sheets. " +
            "Inverted-T foundation beams under column rows are solved as a grillage on elastic soil (Winkler, ks × 0.5–2): the ribs get TT " +
            "marks and K-B sheets (main bars at the bottom under the columns, at the top in the spans), the wings K-TH strip sections. " +
            "Each plan shows one representative bar per position with its " +
            "distribution line and label 'n Ø/s L=', the bar table sits above the legend and the level key. Returns the sheet list.",
            Obj(("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_stairs",
            "Draw the stair sheets K-SH. For every stair (mark) the first sheet is the building section in height: longitudinal A-A along the flights " +
            "and transverse B-B, 1:50 from the raft to the top floor, cut concrete grey without joints between monolithic elements, elements behind " +
            "the cut plane in thin lines with hidden lines removed, levels, n×r and storey dimensions, grids with bubbles, the main bars of the cut " +
            "flights, a 1:50 plan with the cut lines and a data table (vertical sheet A2 → A1V → A0V; A2 horizontal for a low building). Every stair form is drawn: U, single flight, " +
            "in-line, L, three flights round a well, helical (curved Revit run path), cantilever steps, sawtooth (folded plate), transverse between walls. " +
            "Then the reinforcement sheets (A1 landscape, one stair type per sheet; identical storeys merged ×n) for the monolithic flights, " +
            "helical flights and flights with winders included (shell finite elements: bending, torsion and in-plane forces; two meshes with closed stirrups; plan of the " +
            "bottom and top bars, section per leg or the developed section, bar table and checks). Cantilever, sawtooth and transverse stairs get a warning that they need a special detail. " +
            "Flights and landings come from Revit (Stair elements with steps; landings without rise). Each flight is designed as a cranked " +
            "slab from the floor slab/raft to the landing's far support with a two-level load (flight 25·(t/cosα + r/2), landing 25·t, finishes, " +
            "4 kN/m² live; 1.35G + 1.5Q), M = 0.8·M0 in span and M0·8/12 over the knees when both ends are monolithic, l/d (EC2 7.4.2) and " +
            "VRd,c. Knees: bars on the concave face cross and run straight to the opposite cover with ≥ lbd past the face intersection, the " +
            "convex face gets a bent bar, 2Ø8 at every knee; distribution Ø8/20 bottom, Ø8/25 top; landing transverse bars in both faces. " +
            "Sheet: longitudinal section per flight 1:25 with every bar in its true shape and drawn again exploded beside the section with segment " +
            "lengths and '(n) nØd/s L=', plan 1:50 with cut lines, cross-section 1:20, design data table, bar table and summary. " +
            "Change the bars of a stair with edit_rebar on 'shkallë:<flight id>' (fields kryesoret, sipër, shpërndarëse).",
            Obj(("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_ramps",
            "Design and draw the car-ramp reinforcement sheets K-RA (one ramp per sheet, smallest landscape format). A ramp is a slab whose type " +
            "contains RAMP or whose outline has different levels; the slope, horizontal length and clear width come from a plane fit of the outline. " +
            "Scheme: transverse slab on the two side walls when both sides have walls over ≥ 80 % of the length and B ≤ 7 m (basement ramps), " +
            "otherwise longitudinal between the end supports, or slab on ground. Loads cat. F: g = 25·h + 1.5, q = 2.5 kN/m²; Mspan = pEd·l²/10, " +
            "Msupport = pEd·l²/12, VRd,c, crack control wk ≤ 0.3 mm with the bar spacing of EC2 table 7.3N; cover top 35 + 10 mm grooves, bottom 30. " +
            "Full top mesh ≥ Ø10/20; distribution ≥ 20 % and ≥ Ø10/20. Ends: into a raft the bars run straight ≥ lbd; at a slab knee the concave-face " +
            "bars cross ≥ max(lbd, 40Ø) and the convex face is bent (Δα ≤ 6°: both bent + U Ø8/20); free edge: U with legs ≥ 2h and 2Ø12. " +
            "Sheet: longitudinal section 1:50 with all bars and levels, rotated plan 1:100 with cuts, cross-section 1:20 with the walls, knee/edge details " +
            "1:20, design data, bar table and summary. Change the bars with edit_rebar on 'rampë:<slab id>' (fields kryesoret, sipër, shpërndarëse).",
            Obj(("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_pools",
            "Design and draw the swimming-pool reinforcement sheets K-PI (EN 1992-3, one pool per sheet, smallest landscape format). A pool is a " +
            "slab whose type contains PISHIN/POOL/BASEN with four walls standing on it (rectangular tank); its walls are then left out of the wall " +
            "sheets K-M and the slab out of K-S. Cantilever walls from the base: case A empty with earth K0·γ·z + K0·q, case B full without earth " +
            "(fill test), factor 1.35; every face ≥ kc·k·fctm·(h/2)/fyk, Ø12–16, spacing ≤ 150; crack control for tightness class 1: early-age " +
            "restraint wk = sr,max·0.5·(αc·T1 + εca) and flexure (EC2 7.3.4) ≤ wk1 = 0.225(1 − hD/45h); VRd,c at the base; uplift when groundwater " +
            "is given. Covers 50 water / 35 earth / 40 bottom. Joint: L starter bars of both faces with feet ≥ lbd in the bottom mesh, top mesh bent up " +
            "≥ lbd at the outer face, 15×15 haunch with bent bars, kicker 15 cm with hydrophilic strip; vertical corners with U bars (legs 60Ø) and " +
            "haunch bars; wall top U + 2Ø12; chairs only as closed ties. Sheet: sections a-a/b-b 1:25, bottom plan 1:50, corner and wall–bottom " +
            "details 1:10, design data, bar table, summary and notes. Change the bars with edit_rebar on 'pishinë:<slab id>' (fields vertikale ujë, " +
            "vertikale dhé, horizontale, fundi poshtë, fundi sipër).",
            Obj(("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_joists",
            "Design and draw the joist-slab (rib and block, 'traveta') detail sheets K-ST, one per floor plan (or typical plan). Joist panels are slabs " +
            "whose type contains TRAVET/ST 30/BLLOK/LATERO/POLIST/EPS (one-way when the name says NJË DREJTIM/1D, else two-way) and the empty " +
            "panels closed by beams that the structural plans draw as cross joists. Each rib is a T-beam with b = i (62.5 cm): q_r = pEd·i, " +
            "M+ = q·l²/8, /11, /16 and M− = q·lm²/9 or /11 over continuous supports, max(0.25·M+, q·l²/24) at monolithic edges; two-way panels share " +
            "the load by Marcus. Bars per rib: Poz. 1 precast joist base (2Ø10 from the maker), Poz. 2 bottom add when needed, Poz. 3 bottom tie 1Ø12 " +
            "through every support (L at edges), Poz. 4 top bars at supports (L leg down at edges), Poz. 5 topping mesh Ø6/20 (Ø8/20 seismic), " +
            "Poz. 6 distribution ribs 2Ø12 + 1Ø12 for l > 4.5 m. Shear without links: solid band (rounded to 25 cm) where VEd > VRd,c; l/d × 0.8. " +
            "Sheet: typical cross-section 1:5, distribution-rib and rib-crossing details 1:10, longitudinal section along each rib type 1:20 with the " +
            "beams, rib-type table, bar table, summary and the rib-type plan 1:100 with grids (bottom right). Change the bars with edit_rebar on " +
            "'traveta:<slab id>' (fields poshtë, sipër, rrjeta).",
            Obj(("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."))),
        new Tool("draw_cutting",
            "Reinforcement quantities of the whole project (all element kinds) and the cutting plan from 12 m stock with minimum waste; draws sheets K-PR-01… and returns the summary per diameter.",
            Obj()),
        new Tool("draw_pack",
            "Draw a sheet pack (.vkpack) that VAEKU struct built: finished sheets with their place in model space. AutoCAD computes " +
            "nothing; the sheets of the pack replace the previous ones with the same prefix (or only the same codes for a partial pack). " +
            "VAEKU struct sends this itself for Design → AutoCAD.",
            Obj(new[] { ("path", "string", "Full path of the .vkpack file."),
                        ("layouts", "boolean", "Also create one paper-space layout per sheet (default false)."),
                        ("delete", "boolean", "Delete the file after drawing (default true).") }, new[] { "path" })),
        new Tool("list_sheets", "Sheets drawn in this session: code, title, format and position.", Obj(), true),
        new Tool("sheet_image",
            "Picture of a drawn sheet as AutoCAD shows it (zooms the active view to the sheet and captures it as PNG).",
            Obj(new[] { ("code", "string", "Sheet code, e.g. K-K-01 or K-PR-01."),
                        ("width", "integer", "Image width in pixels (default 1400, max 2400).") }, new[] { "code" })),
        new Tool("set_column_rebar",
            "Enter the reinforcement of a column by hand (Urim's override); the plugin checks it at once. Empty longitudinal and " +
            "stirrups remove the override. Saved in vk_manual.json next to the project.",
            Obj(new[] { ("target", "string", "Column mark (K1) or grid location (B/3)."),
                        ("level", "string", "Storey name (e.g. KATI 1) or * for all (default *)."),
                        ("longitudinal", "string", "Longitudinal bars: 12Ø20, 12d20 or 4x3d20."),
                        ("stirrups", "string", "Stirrups: 8/10/15 = Ø8 at 10 cm in critical zones, 15 cm in the middle.") }, new[] { "target" })),
        new Tool("edit_rebar",
            "Live reinforcement editor (the same as clicking an element in AutoCAD): element is a reference 'kind:id' with kind kolonë | tra | " +
            "mur | soletë | themel | shkallë | rampë | pishinë | traveta and id the Revit/MIDAS element id (columns: the storey's column element; stairs: any flight; ramps: the ramp slab; pools: the pool slab; joists: the joist slab). Without values it returns the " +
            "fields (key, plugin value, current value), the EC2/EC8/MIDAS checks and the verdict. values = {key: value} recalculates live " +
            "(e.g. {\"gjatësor\":\"4x4Ø20\",\"stafat\":\"Ø8/10/15\"}, beams {\"sipër\":\"2Ø16\",\"poshtë 1\":\"4\",\"stafat\":\"Ø10/10/20\"}, " +
            "walls {\"vertikale\":\"Ø12/20\"}, slabs {\"poshtë X\":\"Ø10/15\"}, footings {\"poshtë u\":\"Ø14/15\"}, stairs and ramps {\"kryesoret\":\"Ø12/15\",\"sipër\":\"Ø10/15\"}, pools {\"horizontale\":\"Ø14/15\"}, joists {\"poshtë\":\"1Ø12\",\"sipër\":\"2Ø12\"}); an empty value returns that " +
            "field to the plugin. apply=true saves to vk_manual.json and redraws that category's sheets; reset=true removes the element's overrides.",
            Obj(new[] { ("element", "string", "Element reference kind:id, e.g. kolonë:C12, tra:B7, mur:W3, soletë:S1, themel:F2."),
                        ("values", "object", "Field values to try (keys as returned without values)."),
                        ("apply", "boolean", "Save the values and redraw the sheets (default false = only try)."),
                        ("reset", "boolean", "Remove the element's manual overrides (back to the plugin).") }, new[] { "element" })),
        new Tool("set_sheet",
            "Choose the sheet format and the drawing scales by hand for one element or a whole sheet type (Urim sometimes picks them " +
            "himself): mark = column mark (K1), wall or core (MURI 1, KAFAZI 1) or a sheet type (K-K, K-M); empty mark = all columns. " +
            "Auto / 0 removes the choice. The choice is saved in vk_fletet.json and used the next time the sheets are drawn " +
            "(draw_columns, draw_walls). bring = put other elements on the sheet of mark (Urim: a nearly empty sheet takes a beam from another sheet): they are tried first and saved only if they fit; copy=true keeps them on their own sheet too; send_back returns them. " +
            "A choice that does not fit is reported as a sheet warning. Returns the saved choices.",
            Obj(("mark", "string", "Element mark or sheet type (K-K, K-M); empty = all columns."),
                ("fit", "string", "Arrange ALL sheets of the type (empty mark = every type) in A3, A2, A1 or A0: small ones are joined, big ones split or drawn smaller; Auto removes it."),
                ("bring", "string", "Marks, sheet keys or sheet codes to place on the sheet of mark (T3; T4 or K-B-08)."), ("copy", "boolean", "With bring: copy instead of move."), ("send_back", "string", "Elements brought to the sheet of mark that go back to their own sheet."),
                ("format", "string", "Auto, A3V, A2, A1V, A0V, A3, A2H, A1, A0."),
                ("view_scale", "integer", "Elevation scale: 50, 75 or 100; 0 = automatic."),
                ("section_scale", "integer", "Section scale: 10, 20 or 25; 0 = automatic."),
                ("detail_scale", "integer", "Detail scale (column joint details on K-K, lintel details on K-M): 20, 25 or 50; 0 = automatic (1:25, 1:50 when 1:25 does not fit)."))),
        new Tool("open_window",
            "Open the component window in AutoCAD for Urim (like NAVIATE Column Reinforcement): left the element list with KALON / NUK KALON, " +
            "middle the live K-K / K-M sheet (blocks can be dragged), right the rebar panel, top the sheet format and scales. Nothing is drawn " +
            "in AutoCAD until he presses DESIGN (or you call draw_columns / draw_walls). Returns the element list with the check verdicts.",
            Obj(("kind", "string", "columns or walls."), ("mark", "string", "Element to select (K1, MURI 1, M1, KAFAZI 1, BAZAMENTI); optional."))),
        Details,
        new Tool("move_block",
            "Move one block of an element's sheet by hand, as dragging it in the component window: blocks are named pamja (elevation), prerja1… " +
            "(sections), stafa1… (stirrup sketches, one per stirrup type), tabela, permbledhje, vendndodhja, nyja N1… (column joint details), " +
            "arkitra (lintel details). Without block: lists the " +
            "blocks with their positions (mm on the sheet, origin bottom-left). The move is saved in vk_fletet.json and used by every later " +
            "drawing of the sheet; a block moved outside the drawing area or onto another block gives a sheet warning. delete=true removes " +
            "the block from the sheet (as the Delete key in the window; also at DESIGN). reset=true puts all blocks of the sheet back where " +
            "the plugin places them, deleted ones included.",
            Obj(("mark", "string", "Element mark (K1, MURI 1, M1) or BAZAMENTI."), ("block", "string", "Block name; empty = list the blocks."),
                ("dx", "number", "Move to the right in mm of paper (negative = left)."), ("dy", "number", "Move up in mm of paper (negative = down)."),
                ("delete", "boolean", "Remove the block from the sheet."), ("reset", "boolean", "Put all blocks of the sheet back."))),
        new Tool("get_rules", "Current reinforcement rules (Urim's settings: concrete, steel, ductility class, covers, diameters…) as JSON.",
            Obj(), true),
        new Tool("set_rules",
            "Change reinforcement rules: the given JSON object is merged into vk_rregullat.json of the project, then the project is " +
            "re-designed and re-checked. Example: {\"class\":\"DCH\",\"concrete\":\"C30/37\"}.",
            Obj(new[] { ("rules", "object", "Partial rules object (keys as returned by get_rules).") }, new[] { "rules" })),
        new Tool("draw_index",
            "Draw the front sheets K-00 cover, K-01 list of the sheets already in the drawing (natural sort) and the technical specifications; " +
            "optionally one layout per sheet, in the order of the list.",
            Obj(("layouts", "boolean", "Create one layout per sheet, ordered like the list (default false)."))),
        new Tool("set_project",
            "Title-block data of the project (vk_projekti.json), written on every sheet: object, investor, location, phase, engineer, checker, date. " +
            "Only the given keys change; an empty string restores the value of the model. Returns the current values. Concrete and steel come from set_rules.",
            Obj(ProjectFile.Fields.Select(f => (f.Name, "string", f.Name switch
            {
                "phase" => "Project phase, e.g. " + string.Join(", ", ProjectFile.Phases.Take(2)) + ".",
                "object" => "Name of the building as it must appear on the sheets (\\n = new line).",
                "date" => "Date as text, e.g. 12.2026.",
                _ => f.Label + ".",
            })).ToArray(), Array.Empty<string>())),
        new Tool("run_command",
            "Send a command line to AutoCAD, e.g. \"_.ZOOM _E\" or \"VKKONTROLLO\". It runs asynchronously after this call returns.",
            Obj(new[] { ("command", "string", "Command line text (a trailing space/Enter is added).") }, new[] { "command" })),
        new Tool("read_log", "Last lines of the plugin log (%LOCALAPPDATA%\\VAEKU\\VaekuCad.log): errors with stack traces and steps.",
            Obj(("lines", "integer", "Number of lines (default 80).")), true),
    };

    /// <summary>Serveri i pluginit në AutoCAD.</summary>
    public static readonly McpServer Server = new(ServerName, PipeName, "AutoCAD", Instructions, Tools);
}
