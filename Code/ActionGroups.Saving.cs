using System.Globalization;
using HarmonyLib;
using KSA;

namespace ActionGroups;

// Keeps the groups with their parts through saving, loading, copying and launching
public partial class Mod
{
    private const string FileName = "actiongroups.txt";

    private static void PatchSaving(Harmony harmony)
    {
        var toInstance = AccessTools.GetDeclaredMethods(typeof(Part)).Single(m => m.Name == "GetReferenceWithChildren" && m.GetParameters().Length > 1);
        harmony.Patch(toInstance, postfix: Hook(nameof(AfterToInstance)));
        harmony.Patch(Method(typeof(Part), "RegenerateFromPartInstance"), postfix: Hook(nameof(AfterToPart)));
        harmony.Patch(Method(typeof(VehicleSaveData), "WriteTo", typeof(DirectoryInfo)), postfix: Hook(nameof(AfterVehicleWrite)));
        harmony.Patch(Method(typeof(VehicleSaveData), "LoadFrom", typeof(UncompressedVehicleSave)), postfix: Hook(nameof(AfterVehicleRead)));
        harmony.Patch(Method(typeof(UniverseData), "WriteTo", typeof(DirectoryInfo)), postfix: Hook(nameof(AfterGameWrite)));
        harmony.Patch(Method(typeof(UniverseData), "LoadFrom", typeof(UncompressedSave)), postfix: Hook(nameof(AfterGameRead)));
    }

    private static void AfterToInstance(Part __instance, PartInstance __result)
    {
        if (_ofPart.TryGetValue(__instance, out var groups)) groups.Bits.CopyTo(_ofInstance.GetOrCreateValue(__result).Bits, 0);
    }

    private static void AfterToPart(PartInstance newPartInstance, Part __result)
    {
        if (_ofInstance.TryGetValue(newPartInstance, out var groups)) groups.Bits.CopyTo(_ofPart.GetOrCreateValue(__result).Bits, 0);
        else _ofPart.Remove(__result);
    }

    // ---- files: one line per part and kind, "vehicle <tab> number of the part in that vehicle <tab> kind <tab> groups"

    private static IEnumerable<PartInstance> All(PartInstance? part)
    {
        var todo = new Stack<PartInstance>();
        if (part != null) todo.Push(part);
        while (todo.TryPop(out var next))
        {
            yield return next;
            if (next.Children != null) foreach (var child in next.Children) todo.Push(child);
        }
    }

    private static IEnumerable<VehicleSaveData> Vehicles(UniverseData game) => game.CelestialSystems.SelectMany(s => s.Vehicles);

    private static void Write(DirectoryInfo directory, IEnumerable<VehicleSaveData> vehicles)
    {
        try
        {
            var lines = new List<string>();
            foreach (var vehicle in vehicles)
                foreach (var part in All(vehicle.RootPartInstance))
                    if (_ofInstance.TryGetValue(part, out var groups))
                        for (var kind = 0; kind < KindCount; kind++)
                            if (groups.Bits[kind] != 0) lines.Add($"{vehicle.Id}\t{part.LocalInstanceId}\t{(Kind)kind}\t{groups.Bits[kind]}");
            if (lines.Count > 0) File.WriteAllLines(Path.Combine(directory.FullName, FileName), lines);
        }
        catch (Exception e) { Log($"the groups could not be saved: {e.Message}"); }
    }

    private static void Read(DirectoryInfo directory, IEnumerable<VehicleSaveData> vehicles, bool anyName)
    {
        try
        {
            var file = Path.Combine(directory.FullName, FileName);
            if (!File.Exists(file)) return;
            var saved = new Dictionary<(string, uint), Groups>();
            foreach (var line in File.ReadAllLines(file))
            {
                var parts = line.Split('\t');
                if (parts.Length == 4 && uint.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
                    && Enum.TryParse<Kind>(parts[2], out var kind) && (int)kind is >= 0 and < KindCount
                    && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bits))
                {
                    var key = (anyName ? "" : parts[0], number);
                    if (!saved.TryGetValue(key, out var groups)) saved[key] = groups = new Groups();
                    groups.Bits[(int)kind] = bits & ((1 << GroupCount) - 1);
                }
            }
            foreach (var vehicle in vehicles)
                foreach (var part in All(vehicle.RootPartInstance))
                    if (saved.TryGetValue((anyName ? "" : vehicle.Id, part.LocalInstanceId), out var groups)) groups.Bits.CopyTo(_ofInstance.GetOrCreateValue(part).Bits, 0);
        }
        catch (Exception e) { Log($"the groups could not be read: {e.Message}"); }
    }

    private static void AfterVehicleWrite(VehicleSaveData __instance, DirectoryInfo directory) => Write(directory, new[] { __instance });
    // a saved vehicle's folder may have been renamed by hand, and there is only one vehicle in it
    private static void AfterVehicleRead(UncompressedVehicleSave uncompressedSave, VehicleSaveData __result) => Read(uncompressedSave.Directory, new[] { __result }, anyName: true);
    private static void AfterGameWrite(UniverseData __instance, DirectoryInfo directory) => Write(directory, Vehicles(__instance));
    private static void AfterGameRead(UncompressedSave uncompressedSave, UniverseData __result) => Read(uncompressedSave.Directory, Vehicles(__result), anyName: false);
}
