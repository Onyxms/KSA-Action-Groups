using Brutal.ImGuiApi;
using Brutal.Numerics;
using KSA;
using QoLity;
using StarMap.API;

namespace ActionGroups;

// The page in the QoLity menu to choose what each key does: a row for everything a part can do, a column for every group
public partial class Mod
{
    private const string PageName = "Action Groups";

    private static readonly List<Part> _lit = new();

    private static int _drawnAt;               // the frame the page was last seen in

    [StarMapAfterGui]
    public void OnAfterGui(double dt)
    {
        QoLityMenu.Draw();
        if (_lit.Count > 0 && ImGui.GetFrameCount() - _drawnAt > 1) Unlight();
    }

    private static void Unlight()
    {
        foreach (var part in _lit) part.HighlightedForPerformance = false;
        _lit.Clear();
    }

    private static void DrawPage()
    {
        _drawnAt = ImGui.GetFrameCount();
        Unlight();
        QoLityMenu.Header("WHAT EACH KEY DOES");
        var tree = Program.Editor is { } editor ? editor.EditingSpace.Parts : Program.ControlledVehicle?.Parts;
        if (tree == null) QoLityMenu.Note("Build or fly a vehicle first.");
        else DrawTable(tree, ImGuiHelper.InterfaceScale);
    }

    // The button in the vehicle editor, between AUTO GROUPS and the stages. In flight the game draws the same list, there it stays away.
    private static void StagingButton(in StagingDrawContext context)
    {
        if (context.IsFlight || Program.Editor == null) return;
        if (ConsoleWidgets.Button("ACTION GROUPS", new float2(ConsoleStyle.ContentAvailWidth(), ConsoleWidgets.ButtonHeight))) QoLityMenu.Toggle(PageName);
        ConsoleWidgets.ItemTooltip("Choose what the number keys and the abort key do [Ctrl+G]");
    }

    // A short list stands at the bottom of its panel: this way the game leaves a row free above it for the button
    private static void RoomForButton(ref float __result)
    {
        if (Program.Editor != null) __result += ConsoleWidgets.ButtonHeight + ImGui.GetStyle().ItemSpacing.Y;
    }

    private static void DrawTable(PartTree tree, float scale)
    {
        QoLityMenu.Note("Tick what each key should do. Backspace is the abort key.");
        const ImGuiTableFlags flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersV;
        if (!ImGui.BeginTable("groups"u8, GroupCount + 1, flags)) return;
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("Part"u8, ImGuiTableColumnFlags.WidthStretch);
        for (var group = 0; group < GroupCount; group++)
            ImGui.TableSetupColumn(group == Abort ? "Abort" : $"{(group + 1) % 10}", ImGuiTableColumnFlags.WidthFixed, (group == Abort ? 42 : 26) * scale);
        ImGui.TableHeadersRow();

        var done = new HashSet<Part>();
        var row = 0;
        foreach (var part in tree.Parts.ToArray())
        {
            if (done.Contains(part)) continue;
            var kinds = KindsOf(part);
            if (kinds.Count == 0) continue;
            var twins = Twins(part, tree);
            done.UnionWith(twins);
            foreach (var kind in kinds) DrawRow(tree, part, twins, kind, row++);
        }
        ImGui.EndTable();
    }

    private static void DrawRow(PartTree tree, Part part, List<Part> twins, Kind kind, int row)
    {
        ImGui.PushID(row);
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        var name = $"{NameOf(part)}{(twins.Count > 1 ? $" x{twins.Count}" : "")}: {Describe(kind)}";
        var tight = ImGui.CalcTextSize(name).X > ImGui.GetContentRegionAvail().X;
        ImGui.PushStyleVar(ImGuiStyleVar.SelectableTextAlign, new float2(0, 0.5f));
        ImGui.Selectable(name, false, ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowOverlap, new float2(0, ImGui.GetFrameHeight()));
        ImGui.PopStyleVar();
        if (tight) ConsoleWidgets.ItemTooltip(name);
        if (ImGui.IsItemHovered())
            foreach (var twin in twins)
            {
                twin.HighlightedForPerformance = true;
                _lit.Add(twin);
            }
        var bits = BitsOf(part, kind);
        for (var group = 0; group < GroupCount; group++)
        {
            ImGui.TableNextColumn();
            var on = (bits >> group & 1) != 0;
            ImGui.PushID(group);
            if (Tick(ref on)) Assign(tree, twins, kind, group, on);
            ImGui.PopID();
        }
        ImGui.PopID();
    }

    // A square box like the game's: dark while it is off, light grey while it is on
    private static bool Tick(ref bool on)
    {
        var size = ImGui.GetFrameHeight();
        var room = ImGui.GetContentRegionAvail().X;
        var at = ImGui.GetCursorScreenPos() + new float2(MathF.Max(0, (room - size) / 2), 0);
        ImGui.SetCursorScreenPos(at);
        var clicked = ImGui.InvisibleButton("##on"u8, new float2(size, size));
        if (clicked) on = !on;
        var draw = ImGui.GetWindowDrawList();
        var gap = MathF.Round(size * 0.18f);
        var min = at + new float2(gap, gap);
        var max = at + new float2(size - gap, size - gap);
        var round = ConsoleStyle.FrameRoundingPx / 2;
        draw.AddRectFilled(min, max, on ? ConsoleStyle.ActiveToolU32 : ConsoleStyle.InsetU32, round);
        draw.AddRect(min, max, ImGui.IsItemHovered() ? ConsoleStyle.TextPrimaryU32 : ConsoleStyle.FrameU32, round);
        return clicked;
    }

    // Some parts have no name of their own, only an id such as CoreLandingA_Prefab_MediumLandingLegA: "Medium Landing Leg A"
    private static string NameOf(Part part)
    {
        var name = part.DisplayName;
        var at = name.IndexOf("_Prefab_", StringComparison.Ordinal);
        return at < 0 ? name : System.Text.RegularExpressions.Regex.Replace(name[(at + 8)..], "(?<=[a-z])(?=[A-Z0-9])", " ");
    }

    // The part and the others placed with it in symmetry
    private static List<Part> Twins(Part part, PartTree tree)
    {
        var twins = new List<Part> { part };
        if (part.SymmetryLink is { } link)
            foreach (var layer in link.Symmetries)
                foreach (var twin in layer.Parts)
                    if (twin.Tree == tree && !twins.Contains(twin)) twins.Add(twin);
        return twins;
    }

    private static void Assign(PartTree tree, List<Part> parts, Kind kind, int group, bool on)
    {
        foreach (var part in parts)
        {
            ref var bits = ref _ofPart.GetOrCreateValue(part).Bits[(int)kind];
            bits = on ? bits | 1 << group : bits & ~(1 << group);
        }
        tree.HasUnsavedChanges = true;
        if (Program.Editor is { } editor) RememberForUndo(editor, parts);
        Log($"{NameOf(parts[0])} x{parts.Count} {Describe(kind)}: {NameOf(group)} {(on ? "on" : "off")}");
    }
}
