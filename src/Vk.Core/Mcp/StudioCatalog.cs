using System.Text.Json.Nodes;
using Vk.Core.Drawing;
using Vk.Core.Edit;

namespace Vk.Core.Mcp;

using Tool = McpCatalog.Tool;

/// <summary>
/// Mjetet që VAEKU struct (programi më vete, pa AutoCAD) i jep Claude-it ose ChatGPT-së. Ura është e njëjta (VkMcp.exe --studio),
/// kanali i vetë: pluginu në AutoCAD dhe programi mund të jenë të lidhur njëkohësisht.
/// </summary>
public static class StudioCatalog
{
    public const string ServerName = "vaeku-studio";
    public const string PipeName = "VAEKU_Studio_MCP";
    /// <summary>I vetmi mjet që e kryen vetë ura: hap programin kur është i mbyllur.</summary>
    public const string Start = "start";

    public const string Instructions =
        "Bridge to VAEKU struct, the user's standalone Windows program that reinforces concrete buildings (Albanian practice, EC2/EC8). " +
        "Every call acts on the program the user has open in front of them, so they see the result live. " +
        "Typical flow: status (start if it is closed) → load_midas / load_revit / load_files / load_demo → check → list_elements → " +
        "sheet_image to look at a sheet → edit_rebar, edit_plan, set_rules or set_sheet to change things → check again → export, export_excel or export_report. " +
        "A project is one .vaeku file (model and all changes): save_project writes it, load_files opens it. A project that already has a file is saved to it after every applied change. " +
        "Always try a change first (apply=false) and apply it when the user agreed. Export PDF only when the user explicitly asks for PDF. " +
        "Call every column, wall and beam by its mark. Answer the user in Albanian; results and messages are in Albanian. Lengths: cm in edit_plan, mm of paper in move_block.";

    static readonly string Kinds = "columns, beams, walls, cores, basement, slabs, foundations, stairs, ramps, pools, details or plan";
    static JsonObject Obj(params (string Name, string Type, string Desc)[] props) => McpCatalog.Obj(props);
    static JsonObject Need(string[] required, params (string Name, string Type, string Desc)[] props) => McpCatalog.Obj(props, required);

    // para listës: fushat statike merren me radhë
    static readonly (string, string, string) Update = ("update", "boolean", "Put the new model into the open .vaeku project and keep its plan changes, manual rebar, rules and sheets (default false = a new project)."),
        Discard = ("discard", "boolean", "Drop the changes of the open project that are not saved in its file. Only when the user says so (default false = refuse).");

    public static readonly IReadOnlyList<Tool> Tools = new[]
    {
        new Tool("status",
            "State of VAEKU struct: version, loaded project (levels, element counts, rules), check totals, open window and unsaved changes, " +
            "and the links to MIDAS, Revit and AutoCAD.", Obj(), true),
        new Tool(Start, "Open VAEKU struct on the user's computer when it is not running, and wait until it answers.", Obj()),
        new Tool("load_midas",
            "Load the structural model from the MIDAS Gen NX that is open and connected to its API. The key is the one saved in the " +
            "\"Lidhjet\" window (never returned). Replaces the open project; it is designed and checked at once.",
            Obj(("raw_folder", "string", "Load this folder of MIDAS tables from disk instead of asking MIDAS (optional)."), Update, Discard)),
        new Tool("load_revit",
            "Export the model and its rebar from the open Revit (through the user's own Revit MCP server, chosen in the \"Lidhjet\" window) " +
            "to vk_cad.json and load it. with_midas=true also takes the forces from the MIDAS tables downloaded before.",
            Obj(("with_midas", "boolean", "Geometry from Revit, forces from the MIDAS tables already on disk (default false)."), Update, Discard)),
        new Tool("load_files", "Open a saved project (.vaeku), or load a Revit export (vk_cad.json) and/or a MIDAS raw folder from disk.",
            Obj(("project_file", "string", "Full path of the .vaeku project; the other two are then not used."), ("revit_json", "string", "Full path of vk_cad.json."),
                ("midas_raw", "string", "Full path of the MIDAS raw folder."), Update, Discard)),
        new Tool("load_demo", "Load a built-in demo project. Without kind: returns the list of demos.",
            Obj(("kind", "string", "Demo key from the list, e.g. Demo, demoPlane, demoMure."), Discard)),
        new Tool("save_project", "Save the open project (model, plan changes, manual rebar, rules, sheets) to one .vaeku file. Without path: to the file it was opened from.",
            Obj(("path", "string", "Full path of the .vaeku file; needed the first time."), ("overwrite", "boolean", "Replace another existing file (default false)."))),
        new Tool("check",
            "Reinforcement check of the loaded project (pass / fail / no rebar and what is missing), with the failing EC2/EC8 lines.",
            Obj(("category", "string", "column, beam, wall, slab, foundation or all (default all)."),
                ("only_failing", "boolean", "Only elements that do not pass (default true)."),
                ("where", "string", "Filter: element mark (K1) or grid location (B/3)."),
                ("details", "boolean", "Include every check line, not just the failing ones.")), true),
        new Tool("list_elements",
            "Elements of one component window: mark, place, size, verdict and the reference (kind:id) that edit_rebar takes. " +
            "kind=plan lists the elements of one floor with their ids and coordinates in cm, for edit_plan, and the analytic links that are not direct (rigid link with its offset, free end, not connected).",
            Need(new[] { "kind" }, ("kind", "string", $"One of: {Kinds}."),
                ("level", "string", "Only for plan: the storey name (default: the first storey above the foundation)."),
                ("only_failing", "boolean", "Only elements that do not pass (default false).")), true),
        new Tool("list_sheets", "Sheets of one component (or of the whole project): code, format, scales, title and warnings. Building all of them takes a while.",
            Obj(("kind", "string", $"One of: {Kinds}, cutting; empty = the whole project.")), true),
        new Tool("sheet_image",
            "Picture (PNG) of a sheet as it will be printed. Give code (K-K-01, K-SP-02), or kind and mark (columns, K1).",
            Obj(("code", "string", "Sheet code."), ("kind", "string", $"One of: {Kinds}, cutting."), ("mark", "string", "Element mark, e.g. K1 or MURI 1."),
                ("block", "string", "Zoom to one block of the sheet (names from move_block), optional."),
                ("width", "integer", "Image width in pixels (default 1600, max 3000).")), true),
        new Tool("open_window", "Open the component window in the program so the user sees the element: list, sheet and rebar panel.",
            Need(new[] { "kind" }, ("kind", "string", $"One of: {Kinds}."), ("mark", "string", "Element to select (K1, MURI 1), optional."))),
        new Tool("window_image", "Picture (PNG) of what the program shows now: the open component or plan window, or the start page.", Obj(), true),
        new Tool("edit_rebar",
            "Reinforcement of one element, the same fields as the panel of its window. element = the reference kind:id from list_elements. " +
            "Without values it returns the fields (key, program value, current value), the EC2/EC8/MIDAS checks and the verdict. " +
            "values = {key: value} recalculates (columns {\"gjatësor\":\"4x4Ø20\",\"stafat\":\"Ø8/10/15\"}, beams {\"sipër\":\"2Ø16\",\"poshtë 1\":\"4\"}, " +
            "walls {\"vertikale\":\"Ø12/20\"}, slabs {\"poshtë X\":\"Ø10/15\"}, stairs {\"kryesoret\":\"Ø12/15\"}); an empty value returns the field to " +
            "the program. apply=true saves; reset=true removes the element's manual values.",
            Need(new[] { "element" }, ("element", "string", "Element reference, e.g. kolonë:C12, tra:B7, mur:W3, soletë:S1, themel:F2."),
                ("values", "object", "Field values to try (keys as returned without values)."),
                ("apply", "boolean", "Save the values (default false = only try)."),
                ("reset", "boolean", "Remove the element's manual values (back to the program)."))),
        new Tool("set_column_rebar",
            "Enter the reinforcement of a column by hand for one storey or all of them; it is checked at once. Empty longitudinal and stirrups remove it.",
            Need(new[] { "target" }, ("target", "string", "Column mark (K1) or grid location (B/3)."),
                ("level", "string", "Storey name (e.g. KATI 1) or * for all (default *)."),
                ("longitudinal", "string", "Longitudinal bars: 12Ø20, 12d20 or 4x3d20."),
                ("stirrups", "string", "Stirrups: 8/10/15 = Ø8 at 10 cm in critical zones, 15 cm in the middle."))),
        new Tool("edit_plan",
            "Change the structural plan (columns, beams, walls, slabs) without touching the Revit/MIDAS source; beams and slabs follow what moves. " +
            "steps is a list, done as one action: {\"do\":\"move\",\"ids\":[…],\"dx\":20,\"dy\":0,\"follow\":true}, {\"do\":\"copy\",…}, " +
            "{\"do\":\"stretch\",\"ids\":[…],\"end\":1|2,\"dx\":…,\"dy\":…}, {\"do\":\"rotate\",\"ids\":[…],\"angle\":15}, " +
            "{\"do\":\"size\",\"ids\":[…],\"b\":40,\"h\":60} (walls and slabs: b = thickness; isolated footing: b × l = plan size, h = thickness), {\"do\":\"slab\",\"ids\":[…],\"type\":\"solid|joists|cross|flat\",\"h\":30}, " +
            "{\"do\":\"delete\",\"ids\":[…]}, {\"do\":\"add_column\",\"x\":…,\"y\":…,\"b\":40,\"h\":40}, {\"do\":\"add_beam\"|\"add_wall\",\"x\":…,\"y\":…,\"x2\":…,\"y2\":…,\"b\":30,\"h\":50} " +
            "(or \"points\":[[x,y],…]; \"line\":\"mid|outer|inner\" = which face the clicked line is, \"offset\" cm from it; a beam drawn over several columns and walls is split at each of them, \"split\":false keeps it whole; \"upstand\":true = beam above the slab; \"basement\":true = wall against earth on the storeys below ground; add_column takes \"point\":\"center|sw|se|ne|nw\", \"shape\":\"rect|round|l|t|plus|u|oval|hex|oct\", \"t\" = leg thickness, \"mirror\"; \"at\":\"axes\" instead of x, y puts one column at every free crossing (add_beam: one beam in every free span) of the axes, turned with its grid), " +
            "{\"do\":\"add_line\",\"form\":\"line|polyline|spline|rect|circle\",\"points\":[[x,y] or [x,y,R],…],\"closed\":true,\"x\":…,\"y\":…,\"radius\":…,\"b\":…,\"h\":…,\"angle\":…,\"dash\":false,\"print\":false,\"all\":false} (guide line on the plan, not structure; " +
            "\"into\":\"column|beam|wall|basement|slab|opening\" turns it into that element at once: a column of any outline, beams or straight and curved walls along it, with \"bw\",\"hw\" = beam section, \"bw\" = wall thickness, \"hw\",\"drop\" = slab thickness and level), " +
            "{\"do\":\"convert_line\",\"ids\":[\"v1\"],\"to\":\"column|beam|wall|basement|slab|opening\",\"keep\":false}, {\"do\":\"delete_line\",\"ids\":[…]}, " +
            "{\"do\":\"add_text\",\"text\":\"…\",\"x\":…,\"y\":…,\"id\":\"element id\" or \"to\":[x,y],\"size\":2.5,\"angle\":0,\"frame\":false,\"all\":false} (free text on the plan and the sheet; with id or to = a note with an arrow that follows the element; size in mm on paper), {\"do\":\"delete_text\",\"id\":\"s1\"}, " +
            "{\"do\":\"add_dim\",\"ids\":[…],\"axes\":[\"1\",\"2\"],\"across\":false,\"points\":\"faces|centres|total\",\"off\":80} (dimension on the plan and the sheet, always parallel to the first element, or square to it with across; off = cm from its centre to the dimension line, + left of its direction; it is measured again when the elements change), {\"do\":\"delete_dim\",\"id\":\"k1\"}, " +
            "{\"do\":\"sheet\",\"scale\":50,\"format\":\"auto|A3|A2|A1|A0\",\"crop\":[x0,y0,x1,y1],\"own\":true,\"one\":false,\"legend\":true,\"key\":true,\"frame\":true} (how the K-SP sheet of this floor is laid out: scale 0 = automatic, crop in cm = the part of the plan that shows, null = all of it; own true = only this floor, false = the choices shared by all plans; auto true = back to the program's own layout), " +
            "{\"do\":\"mirror\",\"ids\":[…],\"axis\":\"3\" | \"x\":…,\"y\":…,\"angle\":90,\"keep\":true} (across a grid axis or a line; elements on the axis are not doubled), {\"do\":\"array\",\"ids\":[…],\"n\":4,\"dx\":600,\"dy\":0} (n counts the original; add \"m\" and \"row\" for a grid, or \"x\",\"y\" of the centre and \"angle\" in total for a ring), " +
            "{\"do\":\"copy_to_levels\",\"ids\":[…],\"to\":[\"KATI 2\",…]|\"all\"|\"above\"|\"below\",\"replace\":false} (columns and walls take the height of each storey), {\"do\":\"group_walls\",\"ids\":[…],\"name\":\"GRUPI 1\"} (connected walls the user picks are reinforced and drawn together, every storey; {\"do\":\"ungroup_walls\",\"ids\":[…],\"only\":true} takes only these out), {\"do\":\"split\",\"ids\":[…]} (a beam modelled over several columns becomes one beam per span, so that a single span can be moved), " +
            "{\"do\":\"height\",\"ids\":[…],\"base\":-15,\"top\":-15} (column or wall end above + or below − its storey level; or \"h\":320 = new height; add_column and add_wall also take base and top), " +
            "{\"do\":\"add_slab\",\"points\":[[x,y] or [x,y,R],…],\"h\":20,\"drop\":-15,\"corner_radius\":0} (R = the side to the next point is an arc of that radius, + outwards, − inwards; drop = cm from the floor level; also x,y,x2,y2 for a rectangle, or \"shape\":\"circle\",x,y,\"radius\"), " +
            "{\"do\":\"fill_slab\",\"x\":…,\"y\":… (any point inside a bay closed by beams, walls or columns) | \"points\":[[x,y],…] (several bays) | \"whole\":true (one slab for every bay of the floor that has none),\"h\":20,\"drop\":0} (the outline is found by itself: to the beam axis between two bays, to the outer face at the edge; lift shafts and stairs stay open), " +
            "{\"do\":\"add_cantilever\",\"x\":…,\"y\":… (near a free slab edge),\"out\":150,\"whole\":true,\"h\":18,\"drop\":0} (cantilever slab; out = cm from the beam face; whole=false: only the bay between two supports), " +
            "{\"do\":\"contour\",\"id\":\"slab id\",\"op\":\"arc|line|corner|insert|remove\",\"x\":…,\"y\":… (point on the side or the corner),\"radius\":300,\"dx\":0,\"dy\":0,\"major\":false} (arc = the side becomes an arc, corner = rounds the corner, insert = new corner at x+dx,y+dy), " +
            "{\"do\":\"opening\",\"x\":…,\"y\":…,\"x2\":…,\"y2\":…} (opening in a slab), " +
            "{\"do\":\"add_opening\",\"id\":\"wall id\",\"x\":…,\"y\":… (centre) | \"from\":… (cm from wall end 1 to the near jamb),\"w\":90,\"h\":210,\"sill\":0,\"kind\":\"door|window\"} (door or window in a wall; sill = height above the floor), " +
            "{\"do\":\"edit_opening\",\"x\":…,\"y\":… (a point in it),\"dx\":…,\"dy\":…,\"w\":…,\"h\":…,\"sill\":…}, {\"do\":\"delete_opening\",\"x\":…,\"y\":…}, " +
            "{\"do\":\"add_stair\",\"shape\":\"one|line|u|l|angle|three\",\"x\":…,\"y\":…,\"x2\":…,\"y2\":… (box, for one, line, u) | \"angle\":0 (first riser centre and direction of climb),\"turn\":60,\"right\":false,\"width\":120,\"tread\":30,\"t\":18,\"risers\":0,\"gap\":10,\"landing\":\"straight|skew|cut|arc\",\"depth\":120,\"radius\":…,\"skew\":15,\"opening\":true} " +
            "(stair with its landing and the opening in the slab above, on every storey with a slab above it; risers 0 = from the storey height), " +
            "{\"do\":\"set_stair\",\"id\":\"any part of it\",\"turn\":120 (angle between the flights),\"flight\":1 (which turn),\"steps\":[9,10], …the fields of add_stair} (the opening follows; \"angle\" turns the first flight), " +
            "{\"do\":\"add_ramp\",\"shape\":\"line|corner|turn|spiral|poly\",\"points\":[[x,y],…] (line: start, end; corner: start, corner, end; turn: start, where the 180° bend begins, a point on the side it turns to; spiral: centre, start; poly: all corners),\"width\":350,\"t\":20,\"radius\":800 (outer),\"sweep\":360 (spiral, degrees, + left),\"walls\":\"both|outer|none\",\"wall\":25,\"line\":\"mid|left|right\",\"from\":\"storey name\",\"to\":\"storey name\",\"opening\":true} " +
            "(car ramp between two storeys: slabs in slope, side walls, and the opening above where the headroom needs it; default from the open storey down to the one below), " +
            "{\"do\":\"add_pool\",\"shape\":\"rect|circle|poly\",\"points\":[[x,y],…] (rect: two corners; circle: centre, a point on it; poly: all corners),\"bulge\":[0,0.4,…] (poly: arc of the side that starts at each corner),\"angle\":0,\"face\":\"water|outer\" (which face the points are),\"depth\":150,\"wall\":25,\"t\":30 (bottom),\"out\":0 (bottom beyond the wall),\"drop\":0 (wall top below the storey),\"opening\":true} " +
            "(pool: bottom, walls and the opening in the storey slab), {\"do\":\"set_pool\",\"id\":\"its bottom\",\"lx\":800,\"ly\":400,\"radius\":…, …depth, wall, t, out, drop}, " +
            "{\"do\":\"add_pit\",\"points\":[[x,y]] (a point inside a closed lift core on the raft; or two corners of the clear size),\"depth\":140 (from the raft's top),\"t\":0 (bottom; 0 = as the raft),\"wall\":0,\"angle\":0} (lift pit: the raft gets its opening and the pit follows its core), {\"do\":\"set_pit\",\"id\":…,\"depth\":…,\"t\":…,\"wall\":…,\"lx\":…,\"ly\":…,\"refit\":true (clear size of the core again)}, " +
            "{\"do\":\"measure\",\"points\":[[x,y],…],\"area\":false}. " +
            "Excavation: {\"do\":\"dig\",\"id\":\"g1\" (to change one; without it a new pit),\"points\":[[x,y],…] (inner face of the pit; without them: around the raft),\"by_base\":false (points are the foundation outline),\"space\":120,\"depth\":490,\"water\":340|false (cm below ground)," +
            "\"soil\":[{\"name\":\"mbushje|argjilë e butë|argjilë mesatare|argjilë e ngurtë|lym|rërë e shkrifët|rërë mesatare|rërë e dendur|zhavorr|flish i tjetërsuar|shkëmb i butë\",\"t\":150,\"gamma\":19,\"phi\":30,\"c\":5,\"e\":20}] (top down; values of the geological report when known, kN/m³, °, kPa, MPa)," +
            "\"sides\":[{\"side\":1 (0 = all),\"kind\":\"auto|slope|berms|berlin|secant|tangent|spaced|two_rows|diaphragm|sheet_pile|micropiles|jet|nails|panels\",\"hold\":\"auto|none|anchors|struts|slabs\",\"near\":150|false (neighbour, cm away),\"floors\":5,\"near_depth\":150,\"load\":10,\"d\":80,\"step\":65,\"plain\":1,\"len\":1000,\"rows\":1,\"along\":260,\"profile\":\"HEB240\",\"bars\":\"10Ø20\"}]} " +
            "(sizes left out are chosen by the program so that every check passes; the answer lists each side with what fails; sheets K-GR: plan, sections and the details of the protection), {\"do\":\"delete_dig\",\"id\":\"g1\"}. " +
            "Loads on the slabs of this floor: {\"do\":\"load\",\"kind\":\"field\",\"points\":[[x,y],…] (one point in each bay between the beams; without points: every bay),\"use\":\"banim|ballkon|shkallë|zyrë|tavolina|…\" (rules = back to the rules),\"g\":3.0 (permanent over the slab weight),\"q\":2.0 (imposed), kN/m²,\"on\":\"this|same|all\" (same = the typical floors it stands for)}, " +
            "\"kind\":\"zone\" (points = outline), \"wall\" (partition: two points,\"use\":\"tullë 12|tullë 20|tullë 25|bllok|kartongips|xham\",\"h\":0 = up to the beam,\"open\":20 % of openings), \"facade\" (the same wall on all the perimeter beams, no points: use, h, open), \"line\" (two points, g and q in kN/m), \"point\" (x, y, g and q in kN); {\"do\":\"delete_load\",\"id\":\"…\"}, {\"do\":\"copy_loads\"} (this floor's loads on every other floor). The loads that hold everywhere are in the rules (SlabG2, SlabQ). " +
            "Section through the building: {\"do\":\"section\",\"name\":\"1\" (1-1; an existing one is changed),\"points\":[[x,y],[x,y],…] or \"along\":\"length|width\" (the program picks a good line),\"look\":\"north|south|east|west\",\"depth\":300 (cm seen behind the line, 0 = all)," +
            "\"levels\":[\"KATI 1\"] ([] = every storey),\"bars\":true (reinforcement with numbers, steel table and enlarged nodes),\"scale\":0,\"format\":\"auto\",\"off\":[\"kuotat|akset|lartesite|hapesirat|permasat|etiketat|toka|pas|vendi|tabela|hekur-soleta|hekur-trare|hekur-kolona|hekur-mure|hekur-themele\"]," +
            "\"details\":[{\"s0\":0,\"s1\":200,\"z0\":250,\"z1\":400,\"scale\":20}] (cm along the line and level),\"sheet\":\"K-PO-01\" (which sheet of that line) or \"new\" (another sheet from the same line)} (sheets K-PO), {\"do\":\"delete_section\",\"name\":\"1\",\"sheet\":\"K-PO-02\"} (without sheet: the line with all its sheets). " +
            "Storeys: {\"do\":\"levels\",\"above\":6,\"below\":2,\"h\":300} (how many storeys above and below the ground floor), " +
            "{\"do\":\"level_add\",\"above\"|\"below\":\"KATI 2\",\"name\":\"…\",\"h\":320,\"count\":1} (same structure as that storey), {\"do\":\"level_delete\",\"name\":\"KATI 2\"}, " +
            "{\"do\":\"level_set\",\"name\":\"KATI 1\",\"h\":350,\"elev\":…,\"rename\":\"MEZANIN\"}, {\"do\":\"level_names\"} (KATI -1, PERDHE, KATI 1 …). " +
            "Towers (several buildings on one shared basement): {\"do\":\"towers\",\"ground\":\"PERDHE\"} finds them in the model, {\"do\":\"tower_add\",\"from\":\"KULLA A\",\"type\":\"tip\" (follows the original) or \"variant\",\"dx\":…,\"dy\":…,\"angle\":…}, " +
            "{\"do\":\"tower_move\",\"name\":\"KULLA B\",\"dx\":…,\"dy\":…,\"angle\":…}, {\"do\":\"tower_rename\",\"name\":…,\"rename\":…}, {\"do\":\"tower_link\",\"name\":…,\"type\":\"variant\"}, {\"do\":\"tower_delete\",\"name\":…}; the level steps take \"tower\". " +
            "All lengths in cm, ids and coordinates from " +
            "list_elements kind=plan. Without steps: the list of changes made so far. undo = the number of a change in that list to remove. " +
            "Returns the consequences (what is lengthened, what no longer passes). apply=true saves, otherwise only a trial.",
            Obj(("level", "string", "Storey name (default: the first storey above the foundation)."), ("steps", "array", "The changes, in order."),
                ("all_storeys", "boolean", "Columns and walls: every storey (default true) or only this one."),
                ("undo", "integer", "Remove change number N of the saved list."), ("apply", "boolean", "Save (default false = only try)."))),
        new Tool("set_sheet",
            "Choose the sheet format and the drawing scales by hand for one element or a whole sheet type: mark = K1, MURI 1, KAFAZI 1, or a sheet type " +
            "(K-K, K-M, K-B…); empty mark = all columns. Auto / 0 removes the choice. A choice that does not fit gives a sheet warning. fit = A3, A2, A1 or A0 arranges ALL sheets of a type in that format instead (small ones are joined, big ones split or drawn smaller; empty mark = every type). bring = put other elements on the sheet of mark (Urim: a nearly empty sheet takes a beam from another sheet): they are tried first and saved only if they fit; copy=true keeps them on their own sheet too; send_back returns them. Returns the saved choices.",
            Obj(("mark", "string", "Element mark or sheet type; empty = all columns."),
                ("fit", "string", "Arrange every sheet of the type in A3, A2, A1 or A0; Auto removes it."),
                ("bring", "string", "Marks, sheet keys or sheet codes to place on the sheet of mark (T3; T4 or K-B-08)."), ("copy", "boolean", "With bring: copy instead of move."), ("send_back", "string", "Elements brought to the sheet of mark that go back to their own sheet."),
                ("format", "string", string.Join(", ", SheetOptions.Names) + "."),
                ("view_scale", "integer", "Elevation scale: 50, 75 or 100; 0 = automatic."),
                ("section_scale", "integer", "Section scale: 10, 20 or 25; 0 = automatic."),
                ("detail_scale", "integer", "Detail scale: 20, 25 or 50; 0 = automatic."))),
        new Tool("move_block",
            "Move one block of an element's sheet (elevation, a section, a stirrup sketch, the table…), as dragging it with the mouse. Without block: lists " +
            "the blocks with their positions (mm on the sheet, origin bottom-left). delete=true removes the block, reset=true puts everything back.",
            Need(new[] { "mark" }, ("mark", "string", "Element mark (K1, MURI 1, M1) or BAZAMENTI."), ("block", "string", "Block name; empty = list the blocks."),
                ("dx", "number", "To the right in mm of paper (negative = left)."), ("dy", "number", "Up in mm of paper (negative = down)."),
                ("delete", "boolean", "Remove the block from the sheet."), ("reset", "boolean", "Put all blocks of the sheet back."))),
        McpCatalog.Details,
        new Tool("get_rules", "The reinforcement rules in use (concrete, steel, ductility class, covers, diameters…) as JSON.",
            Obj(("search", "string", "Only the rules whose key contains this text (optional).")), true),
        new Tool("set_rules", "Change reinforcement rules of this project: the given object is merged into the rules, then the project is re-designed and re-checked. " +
            "Example: {\"class\":\"DCH\",\"concrete\":\"C30/37\"}.",
            Need(new[] { "rules" }, ("rules", "object", "Partial rules object (keys as returned by get_rules)."))),
        new Tool("set_project",
            "Title-block data written on every sheet. Only the given keys change; an empty string restores the value of the model. Returns the current values.",
            Obj(ProjectFile.Fields.Select(f => (f.Name, "string", f.Label + ".")).ToArray())),
        new Tool("quantities", "Steel by group and diameter (kg), concrete and formwork by group, and the cutting of 12 m bars with its waste.", Obj(), true),
        new Tool("export_excel", "Write the steel and concrete tables of the whole structure, or of one component, to an Excel file (.xlsx).",
            Obj(("path", "string", "Full path of the file (optional: a dated name in the project folder)."), ("kind", "string", $"One of: {Kinds}; empty = the whole structure."),
                ("overwrite", "boolean", "Replace an existing file (default false)."))),
        new Tool("export_report", "Write the technical report (Word .docx) of the project: data, loads, modal analysis, drifts, design of every element, quantities and plans, from the same model as the sheets. " +
            "What is still missing (analysis, designer's data) is marked in the document and named in the answer. The data given here is saved with the project.",
            Obj(new[] { ("path", "string", "Full path of the file (optional: a dated name in the project folder)."), ("overwrite", "boolean", "Replace an existing file (default false).") }
                .Concat(Report.ReportInput.Fields.Select(f => (f.Key, "string", $"{Report.Docx.Plain(f.Name)} ({f.Hint})."))).ToArray())),
        new Tool("export",
            "Write sheets to a DWG or DXF file (AutoCAD 2018; elements in real size, sections to scale, one layout per sheet), or to PDF only when the user explicitly asked for PDF.",
            Need(new[] { "format" }, ("format", "string", "dwg, dxf or pdf."), ("path", "string", "Full path of the file (optional: a dated name in the project folder)."),
                ("kind", "string", $"One of: {Kinds}, cutting; empty = the whole project."), ("marks", "string", "Only these marks, comma separated (K1, K3); empty = all."),
                ("overwrite", "boolean", "Replace an existing file (default false)."))),
        new Tool("export_ifc", "Write the 3D model to IFC4 (Revit, ArchiCAD, Tekla).",
            Obj(("path", "string", "Full path of the file (optional)."), ("overwrite", "boolean", "Replace an existing file (default false)."))),
        new Tool("draw_in_autocad", "Draw sheets directly in the AutoCAD that is open with the VaekuCad plugin (they replace the previous VAEKU sheets of the same kind).",
            Obj(("kind", "string", $"One of: {Kinds}, cutting; empty = the whole project."), ("marks", "string", "Only these marks, comma separated; empty = all."),
                ("layouts", "boolean", "Also one paper-space layout per sheet (default false)."))),
        new Tool("read_log", "Last lines of the program log (%LOCALAPPDATA%\\VAEKU\\VaekuStudio.log): errors with stack traces and steps.",
            Obj(("lines", "integer", "Number of lines (default 80).")), true),
    };

    public static readonly McpServer Server = new(ServerName, PipeName, "VAEKU struct", Instructions, Tools);

    /// <summary>Emri anglisht i komponentit te mjetet → skeda e dritares ("plan" → plani). Null = i panjohur; "cutting" nuk ka dritare.</summary>
    public static string? Component(string? k) => (k ?? "").Trim().ToLowerInvariant() switch
    {
        "columns" or "column" or "kolonat" or "kolona" or "kolonë" or "k-k" => Components.Columns,
        "walls" or "wall" or "muret" or "mur" or "k-m" => Components.Walls,
        "beams" or "beam" or "traret" or "trarët" or "tra" or "k-b" => Components.Beams,
        "cores" or "core" or "kafazi" or "ashensori" => Components.Cores,
        "basement" or "bazamenti" => Components.BasementWalls,
        "slabs" or "slab" or "soletat" or "k-s" or "k-st" => Components.Slabs,
        "foundations" or "foundation" or "raft" or "themeli" or "k-th" => Components.Foundations,
        "stairs" or "stair" or "shkallet" or "shkallët" or "k-sh" => Components.Stairs,
        "ramps" or "ramp" or "rampa" or "k-ra" => Components.Ramps,
        "pools" or "pool" or "pishina" or "k-pi" => Components.Pools,
        "plan" or "plans" or "plani" or "k-sp" or "k-kp" => Components.Plan,
        "details" or "detail" or "detajet" or "detaje" or "k-d" => Components.Details,
        _ => null,
    };
}
