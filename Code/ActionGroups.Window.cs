using Brutal.ImGuiApi;
using Brutal.Numerics;
using KSA;
using StarMap.API;

namespace ActionGroups;

// The window to choose what each key does: a row for everything a part can do, a column for every group
public partial class Mod
{
    private static bool _open, _ready;
    private static readonly List<Part> _lit = new();

    private static void MenuClicked() => _open = !_open;

    [StarMapAfterGui]
    public void OnAfterGui(double dt)
    {
        foreach (var part in _lit) part.HighlightedForPerformance = false;
        _lit.Clear();
        if (!_open || !_ready) return;
        var tree = Program.Editor is { } editor ? editor.EditingSpace.Parts : Program.ControlledVehicle?.Parts;
        var scale = ImGuiHelper.InterfaceScale;
        var screen = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(screen.Pos + (screen.Size - new float2(780, 420) * scale) / 2, ImGuiCond.FirstUseEver);
        if (!ConsoleStyle.BeginWindow("ActionGroups", "ACTION GROUPS", "MOD", ref _open, new float2(780, 420) * scale)) return;
        ConsoleStyle.BeginBody();
        if (tree == null) ImGui.TextDisabled("Build or fly a vehicle first"u8);
        else DrawTable(tree, scale);
        ConsoleStyle.EndBody();
        ConsoleStyle.EndWindow();
    }

    private static void DrawTable(PartTree tree, float scale)
    {
        ImGui.TextWrapped("Tick what each key should do. In flight, press the number, or Backspace to abort."u8);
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
        ImGui.Selectable($"{NameOf(part)}{(twins.Count > 1 ? $" x{twins.Count}" : "")}: {Describe(kind)}", false, ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowOverlap);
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
            if (ImGui.Checkbox("##on"u8, ref on)) Assign(tree, twins, kind, group, on);
            ImGui.PopID();
        }
        ImGui.PopID();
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
