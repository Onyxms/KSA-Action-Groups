using KSA;

namespace ActionGroups;

// What a part can do. A part that can do several things (an escape tower is an engine and a decoupler) has groups for each.
public enum Kind { Engine, Thrusters, Decouple, Parachute, CutParachute, Deploy, Light }

public partial class Mod
{
    private const int KindCount = 7;

    private static string Describe(Kind kind) => kind switch
    {
        Kind.CutParachute => "cut parachute",
        Kind.Deploy => "deploy / retract",
        _ => kind.ToString().ToLowerInvariant(),
    };

    private static List<Kind> KindsOf(Part part)
    {
        var modules = part.SubtreeModules;
        var kinds = new List<Kind>();
        if (modules.Get<EngineController>().Length > 0) kinds.Add(Kind.Engine);
        if (modules.Get<ThrusterController>().Length > 0) kinds.Add(Kind.Thrusters);
        if (modules.Get<Decoupler>().Length > 0) kinds.Add(Kind.Decouple);
        var parachute = modules.Get<ParachuteDeploy>().Length > 0;
        if (parachute) kinds.Add(Kind.Parachute);
        if (modules.Get<ParachuteCut>().Length > 0) kinds.Add(Kind.CutParachute);
        if (!parachute && Moving(part).Count > 0) kinds.Add(Kind.Deploy);   // a parachute opens its own doors
        if (LightOf(part) != null) kinds.Add(Kind.Light);
        return kinds;
    }

    private static List<KeyframeAnimationModule> Moving(Part part)
    {
        var moving = new List<KeyframeAnimationModule>();
        foreach (var module in part.SubtreeModules.Get<KeyframeAnimationModule>()) if (module.ShowDeployRetract) moving.Add(module);
        return moving;
    }

    // After a separation a part can still point at a light switch on the other half
    private static PowerConsumer? LightOf(Part part) => part.LightSwitch is { } light && light.Parent.Tree == part.Tree ? light : null;
}
