using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSA;

namespace ActionGroups;

// Undo and redo in the editor are about the parts, and do not know about groups: the game keeps the old copy of a part
// when it sees no change in it, which would bring back old ticks. So the ticks are remembered by the number the editor
// gives each part, which stays the same through undo and redo, and are put back afterwards.
public partial class Mod
{
    private static readonly ConditionalWeakTable<VehicleEditor, Dictionary<int, int[]>> _ticked = new();
    private static FieldInfo _partIds = null!;
    private static MethodInfo _idOf = null!;

    private static void PatchUndo(Harmony harmony)
    {
        _partIds = AccessTools.Field(typeof(VehicleEditor), "_partIds") ?? throw new MissingFieldException("VehicleEditor._partIds");
        _idOf = Method(_partIds.FieldType, "IdOf", typeof(Part));
        harmony.Patch(Method(typeof(VehicleEditor), "ApplySnapshot"), postfix: Hook(nameof(AfterUndo)));
    }

    private static int IdOf(VehicleEditor editor, Part part) => (int)_idOf.Invoke(_partIds.GetValue(editor), new object[] { part })!;

    private static void RememberForUndo(VehicleEditor editor, List<Part> parts)
    {
        var ticked = _ticked.GetOrCreateValue(editor);
        foreach (var part in parts) ticked[IdOf(editor, part)] = (int[])_ofPart.GetOrCreateValue(part).Bits.Clone();
    }

    private static void AfterUndo(VehicleEditor __instance)
    {
        try
        {
            if (!_ticked.TryGetValue(__instance, out var ticked)) return;
            foreach (var tree in __instance.UnattachedPartTrees.Append(__instance.EditingSpace.Parts))
            {
                if (tree == null) continue;
                foreach (var part in tree.Parts)
                    if (ticked.TryGetValue(IdOf(__instance, part), out var bits)) bits.CopyTo(_ofPart.GetOrCreateValue(part).Bits, 0);
            }
        }
        catch (Exception e) { Log($"error: {e}"); }
    }
}
