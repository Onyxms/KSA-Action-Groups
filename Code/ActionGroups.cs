using System.Reflection;
using System.Runtime.CompilerServices;
using Brutal.GlfwApi;
using Brutal.Numerics;
using HarmonyLib;
using KSA;
using QoLity;
using RenderCore.Input;
using StarMap.API;

namespace ActionGroups;

// Number keys that work the parts you choose, as in Kerbal Space Program, and Backspace to abort.
//
// Which groups a part is in is remembered per part, for each thing it can do, as one bit for every group. The game turns parts into "part
// instances" when it saves, copies, undoes or launches, and back again: the groups go along with them there. Vehicle and
// game files get a small text file next to them, so the game's own files stay as they are.
[StarMapMod]
public partial class Mod
{
    private const int Abort = 10;              // groups 0 to 9 are the keys 1 to 9 and 0
    private const int GroupCount = 11;

    private sealed class Groups { public readonly int[] Bits = new int[KindCount]; }

    private static readonly ConditionalWeakTable<Part, Groups> _ofPart = new();
    private static readonly ConditionalWeakTable<PartInstance, Groups> _ofInstance = new();

    private static readonly Queue<int> _pressed = new();

    [StarMapAllModsLoaded]
    public void OnFullyLoaded()
    {
        try
        {
            var harmony = new Harmony("actiongroups.patches");
            PatchSaving(harmony);
            PatchUndo(harmony);
            harmony.Patch(Method(typeof(InputEvents), "ApplyInputEvents"), prefix: Hook(nameof(EveryFrame)));
            harmony.Patch(Method(typeof(Program), "DispatchKeyEvent"), prefix: Hook(nameof(BeforeKey)));
            harmony.Patch(Method(typeof(SequenceList), "DrawSequenceContent"), prefix: Hook(nameof(StagingButton)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(SequenceList), "LastDrawnStackHeight") ?? throw new MissingMethodException("SequenceList.LastDrawnStackHeight"), postfix: Hook(nameof(RoomForButton)));
            QoLityMenu.Add(6, PageName, DrawPage);
            Log("ready");
        }
        catch (Exception e) { Log($"could not start, the game may have changed: {e.Message}"); }
    }

    private static int BitsOf(Part part, Kind kind) => _ofPart.TryGetValue(part, out var groups) ? groups.Bits[(int)kind] : 0;

    // ---------------------------------------------------------------- the keys

    private static bool BeforeKey(ref GlfwKeyEvent keyEvent, ref bool __result)
    {
        var mods = keyEvent.Mods & (GlfwModifier.Shift | GlfwModifier.Control | GlfwModifier.Alt);
        var press = keyEvent.Action == GlfwKeyAction.Press;
        if (keyEvent.Key == GlfwKey.G && mods == GlfwModifier.Control)
        {
            if (press) QoLityMenu.Toggle(PageName);
            __result = true;
            return false;
        }
        if (mods != 0 || !press || Program.IsEditorOpen || Program.ControlledVehicle is not { } vehicle) return true;
        var group = keyEvent.Key switch
        {
            >= GlfwKey.Number1 and <= GlfwKey.Number9 => keyEvent.Key - GlfwKey.Number1,
            GlfwKey.Number0 => 9,
            GlfwKey.Backspace => Abort,
            _ => -1,
        };
        if (group < 0 || !IsUsed(vehicle, group)) return true;   // an empty group leaves the key to the game and other mods
        _pressed.Enqueue(group);
        __result = true;
        return false;
    }

    private static bool IsUsed(Vehicle vehicle, int group)
    {
        foreach (var part in vehicle.Parts.Parts) if (_ofPart.TryGetValue(part, out var groups) && groups.Bits.Any(bits => (bits >> group & 1) != 0)) return true;
        return false;
    }

    private static void EveryFrame()
    {
        while (_pressed.TryDequeue(out var group))
        {
            try { if (Program.ControlledVehicle is { } vehicle && !Program.IsEditorOpen) Fire(vehicle, group); }
            catch (Exception e) { Log($"error: {e}"); }
        }
    }

    // ---------------------------------------------------------------- what a group does

    private static string NameOf(int group) => group == Abort ? "Abort" : $"Group {(group + 1) % 10}";

    // Things that can be on or off all go the same way: on if any of them was off. Only an abort flips each engine by
    // itself, so that one key can stop the main engines and start the escape tower.
    private static void Fire(Vehicle vehicle, int group)
    {
        if (!vehicle.IsControllable) { TimedAlert.CreateWarning($"{NameOf(group)}: this vehicle cannot be controlled now", 3); return; }

        var engines = new List<IActivate>();
        var thrusters = new List<IActivate>();
        var oneTime = new List<IActivate>();      // decouplers and parachutes: these cannot be undone
        var moving = new List<KeyframeAnimationModule>();
        var lights = new List<PowerConsumer>();
        foreach (var part in vehicle.Parts.Parts)
        {
            foreach (var kind in KindsOf(part))
            {
                if ((BitsOf(part, kind) >> group & 1) == 0) continue;
                var modules = part.SubtreeModules;
                switch (kind)
                {
                    case Kind.Engine: foreach (var x in modules.Get<EngineController>()) engines.Add(x); break;
                    case Kind.Thrusters: foreach (var x in modules.Get<ThrusterController>()) thrusters.Add(x); break;
                    case Kind.Decouple: foreach (var x in modules.Get<Decoupler>()) oneTime.Add(x); break;
                    case Kind.Parachute: foreach (var x in modules.Get<ParachuteDeploy>()) oneTime.Add(x); break;
                    case Kind.CutParachute: foreach (var x in modules.Get<ParachuteCut>()) oneTime.Add(x); break;
                    case Kind.Deploy: moving.AddRange(Moving(part)); break;
                    case Kind.Light: if (LightOf(part) is { } light && !lights.Contains(light)) lights.Add(light); break;
                }
            }
        }

        var ignite = false;
        if (group == Abort)
        {
            foreach (var engine in engines)
            {
                ignite |= !engine.IsActive;
                engine.ToggleIsActive(vehicle);
            }
        }
        else Switch(vehicle, engines);
        Switch(vehicle, thrusters);
        if (moving.Count > 0)
        {
            var deploy = moving.Any(m => m.TimeGoal <= 0);
            foreach (var m in moving) m.TimeGoal = deploy ? m.Shared.Duration : 0;
        }
        if (lights.Count > 0)
        {
            var on = lights.Any(l => !l.LightIsActive);
            foreach (var light in lights) light.LightIsActive = on;
        }
        foreach (var x in oneTime) x.Activate(vehicle);
        if (ignite)   // as the ignition key does, or the escape engine would wait for it
            InputEvents.VehicleInputBuffer.Add(new InputEvents.VehicleInputData { Vehicle = vehicle, Action = InputAction.MainEngineStartup, KeyAction = GlfwKeyAction.Press });

        if (group == Abort) TimedAlert.Create("ABORT", Color.Red, 4);
        else TimedAlert.Create(NameOf(group), Color.Yellow, 2);
        Log($"{NameOf(group)}: {engines.Count} engines, {thrusters.Count} thrusters, {oneTime.Count} decouplers and parachutes, {moving.Count} moving parts, {lights.Count} lights");
    }

    private static void Switch(Vehicle vehicle, List<IActivate> parts)
    {
        var on = parts.Any(p => !p.IsActive);
        foreach (var part in parts) part.SetIsActive(vehicle, on);
    }
}
