using System.Globalization;
using System.Reflection;
using RedLoader;
using SonsSdk;
using SonsSdk.Attributes;
using SUI;
using TheForest.Utils;

namespace WrightFlyer;

public class WrightFlyerMod : SonsMod, ICustomSaveable<Data>, IOnBeforeLoadSaveReceiver
{
    public string Name => "WrightFlyer";
    public bool IncludeInPlayerSave => false;
    public Data Save() => Fleet.Save();
    public void Load(Data data) => Fleet.Load(data);
    bool _setup;

    // On a dedicated server OnSdkInitialized never runs: the same setup happens from whichever of these comes first.
    public void OnBeforeLoadSave() => Setup();

    protected override void OnGameStart()
    {
        Setup();
        Core.Started = true;
    }

    protected override void OnInitializeMod() => Config.Init();

    protected override void OnSdkInitialized()
    {
        if (!Core.Ds) SettingsRegistry.CreateSettings(this, null, typeof(Config));
        Setup();
    }

    void Setup()
    {
        if (!_setup)
        {
            _setup = true;
            SonsSaveTools.Register(this);
            Core.Boot();
        }
        Blueprint.Register();
    }

    static float F(string s, float d) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
    static string[] Args(string a) => (a ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    static Plane Near => LocalPlayer.Transform ? Fleet.Nearest(LocalPlayer.Transform.position) : null;

    // A charged flyer a few metres in front of you (host or alone).
    [DebugCommand("flyer_spawn")]
    static void Spawn(string a)
    {
        if (!LocalPlayer.Transform || Core.Client) return;
        var f = LocalPlayer.Transform.forward;
        f.y = 0;
        f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        var p = LocalPlayer.Transform.position + f * 9;
        p.y = Core.Ground(p);
        var fl = Fleet.Spawn(0, p, Quaternion.LookRotation(f).eulerAngles.y, false);
        if (fl == null) return;
        fl.Charge = fl.Cap;
        Net.State(fl);
        Core.Log($"flyer {fl.Id} at {p:F1}");
    }

    // flyer_charge [batteries]: fills the nearest flyer's box.
    [DebugCommand("flyer_charge")]
    static void Charge(string a)
    {
        if (Near is not { } f) return;
        Net.Act(f, Net.Kind.Charge, (int)F(Args(a).FirstOrDefault(), Plane.RackSize[Plane.Racks - 1]));
    }

    // flyer_upgrade [rack|motor|wheels|all]: fits upgrades to the nearest flyer for free.
    [DebugCommand("flyer_upgrade")]
    static void Upgrade(string a)
    {
        if (Near is not { } f) return;
        var what = Args(a).FirstOrDefault() ?? "all";
        if (what is "rack" or "all") { Net.Act(f, Net.Kind.Upgrade, Net.RackUp); Net.Act(f, Net.Kind.Upgrade, Net.RackUp); }
        if (what is "motor" or "all") Net.Act(f, Net.Kind.Upgrade, Net.MotorUp);
        if (what is "wheels" or "all") Net.Act(f, Net.Kind.Upgrade, Net.WheelsUp);
    }

    // flyer_hurt [hp]: damages the nearest flyer (25 by default).
    [DebugCommand("flyer_hurt")]
    static void Hurt(string a)
    {
        if (Near is not { } f) return;
        Net.Hurt(f, (int)F(Args(a).FirstOrDefault(), 25));
    }

    [DebugCommand("flyer_repair")]
    static void Repair(string a)
    {
        if (Near is not { } f) return;
        Net.Act(f, Net.Kind.Repair, 100);
    }

    [DebugCommand("flyer_remove")]
    static void Remove(string a)
    {
        if (Core.Client || Near is not { } f) return;
        Net.Gone(f);
        Fleet.Remove(f);
    }

    // flyer_board [seat]: sits the local player in the nearest flyer.
    [DebugCommand("flyer_board")]
    static void Board(string a)
    {
        if (Near is not { } f) return;
        Net.Board(f, (int)F(Args(a).FirstOrDefault(), 0));
    }

    // flyer_auto <pitch> <turn> <throttle> | off: flies without the keyboard (tests).
    [DebugCommand("flyer_auto")]
    static void Auto(string a)
    {
        var p = Args(a);
        if (p.Length < 3) { Ride.Auto = null; Core.Log("auto off"); return; }
        Ride.Auto = (F(p[0], 0), F(p[1], 0), F(p[2], 0));
        Core.Log($"auto {Ride.Auto}");
    }

    // flyer_launch [height] [speed]: puts the nearest flyer in the air, level, at speed (tests).
    [DebugCommand("flyer_launch")]
    static void Launch(string a)
    {
        if (Near is not { } f || !f.Mine) return;
        var p = Args(a);
        var h = F(p.ElementAtOrDefault(0), 80);
        var v = F(p.ElementAtOrDefault(1), 20);
        f.Pos.y = f.Ground(f.Pos) + h;
        f.Rot = Quaternion.Euler(0, f.Yaw, 0);
        f.Vel = f.Rot * Vector3.forward * v;
        f.Grounded = false;
        f.Throttle = 0.7f;
    }

    [DebugCommand("flyer_view")]
    static void ViewCmd(string a) => View.Toggle();

    [DebugCommand("flyer_status")]
    static void Status(string a)
    {
        foreach (var f in Fleet.All)
            Core.Log($"#{f.Id} pos={f.Pos:F1} agl={f.Agl:F1} vel={f.Vel:F1} speed={f.Speed:F1} pitch={f.Pitch:F1} bank={f.Bank:F1} yaw={f.Yaw:F0} thr={f.Throttle:F2} charge={f.Charge:F2}/{f.Cap} motors={f.Motors} wheels={f.Wheels} hp={f.Hp:F0} grounded={f.Grounded} spots={string.Join(",", f.Spots.Select(s => s == 0 ? "-" : s == Core.Me ? "me" : "p"))}");
        Core.Log($"ride={(Ride.F?.Id ?? 0)} spot={Ride.Spot} view={View.Chasing}");
    }

    // flyer_tune: list every number; flyer_tune <name> <value> to change one live.
    [DebugCommand("flyer_tune")]
    static void TuneCmd(string a)
    {
        var parts = Args(a);
        var fields = new[] { typeof(Tune), typeof(Fx), typeof(View) }
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static)).Where(f => !f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(float)).ToList();
        if (parts.Length < 2)
        {
            foreach (var f in fields) Core.Log($"{f.DeclaringType.Name}.{f.Name} = {f.GetValue(null)}");
            return;
        }
        var field = fields.FirstOrDefault(f => string.Equals(f.Name, parts[0], StringComparison.OrdinalIgnoreCase));
        if (field == null) { Core.Log("no such number: " + parts[0]); return; }
        field.SetValue(null, F(parts[1], (float)field.GetValue(null)));
        Core.Log($"{field.Name} = {field.GetValue(null)}");
    }
}

public static class Config
{
    public static ConfigCategory Category;
    public static ConfigEntry<bool> ShowLegend, ChaseView, InvertPitch;
    public static ConfigEntry<string> ViewKey;

    public static bool Legend => ShowLegend?.Value ?? true;
    public static bool Chase => ChaseView?.Value ?? true;
    public static bool Invert => InvertPitch?.Value ?? false;
    public static string ViewKeyName => ViewKey?.Value ?? "V";

    public static void Init()
    {
        Category = ConfigSystem.CreateFileCategory("WrightFlyer", "Wright Flyer", "WrightFlyer.cfg");
        ShowLegend = Category.CreateEntry("legend", true, "Controls legend", "Show the controls while in a seat.");
        ChaseView = Category.CreateEntry("chase", true, "View from behind", "Sit down with the view from behind the flyer (the view key switches to your own eyes).");
        InvertPitch = Category.CreateEntry("invert", false, "Invert pitch", "Forward lifts the nose instead of lowering it.");
        ViewKey = Category.CreateEntry("view_key", "V", "View key", "The key that switches between the view from behind and your own eyes.");
    }
}
