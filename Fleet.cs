using Sons.Gui.Input;
using SonsSdk;
using TheForest.Utils;

namespace WrightFlyer;

public class Data
{
    public int Version = 1;
    // Per flyer: x, y, z, yaw, charge, rack, motors, wheels, hp.
    public List<float[]> Flyers = new();
}

// Every flyer in the world: made when a blueprint is finished, flown, saved. What the player can do with the one they
// look at is offered with the game's own key prompt.
public static class Fleet
{
    public static readonly List<Plane> All = new();
    static Data _saved;
    static float _nextFocus, _nextCheck;
    static Transform _ui;
    static Option _focus;

    struct Option
    {
        public Vector3 At;
        public string Text;
        public int Icon;
        public Action Do;
    }

    // What each upgrade takes, in order: a bigger battery box (twice), a second motor, wheels.
    public static readonly (int item, int n)[][] RackCost = { new[] { (Model.Wire, 2), (Model.Tape, 1) }, new[] { (Model.Board, 1), (Model.Wire, 2) } };
    public static readonly (int item, int n)[] MotorCost = { (Model.Board, 1), (Model.Wire, 2), (Model.TechMesh, 1) };
    public static readonly (int item, int n)[] WheelCost = { (Model.Stick, 6), (Model.RopeItem, 2), (Model.Tape, 2) };
    public const int RepairHp = 25;

    public static Plane Find(int id) => All.FirstOrDefault(f => f.Id == id);

    public static Plane Nearest(Vector3 p, float reach = 1e9f)
    {
        Plane best = null;
        var bd = reach * reach;
        foreach (var f in All)
        {
            var d = (f.Pos - p).sqrMagnitude;
            if (d < bd) { bd = d; best = f; }
        }
        return best;
    }

    public static Plane Spawn(int id, Vector3 pos, float yaw, bool announce)
    {
        if (!Parts.Find()) { Core.Log("parts not ready"); return null; }
        if (id <= 0) id = All.Count == 0 ? 1 : All.Max(x => x.Id) + 1;
        var rot = Quaternion.Euler(0, yaw, 0);
        var f = new Plane { Id = id, Pos = pos, Rot = rot, HeardRot = rot, HeardPos = pos };
        f.Build();
        All.Add(f);
        if (announce) Net.State(f);
        return f;
    }

    public static void Remove(Plane f)
    {
        if (f == null) return;
        if (Ride.F == f) Ride.Off(true);
        f.Destroy();
        All.Remove(f);
    }

    // A blueprint finished here (on the host).
    public static void Built(Vector3 pos, float yaw)
    {
        var f = Spawn(0, pos, yaw, false);
        if (f == null) return;
        // Built a little above the ground: it drops onto its skids.
        f.Grounded = false;
        Net.State(f);
        if (f != null) Core.Log($"flyer {f.Id} built at {pos:F0}");
    }

    public static void Enter()
    {
        Parts.Find();
        if (!Core.Host || _saved == null) return;
        foreach (var s in _saved.Flyers)
        {
            if (s.Length < 9) continue;
            var f = Spawn(0, new Vector3(s[0], s[1], s[2]), s[3], false);
            if (f == null) continue;
            f.Charge = s[4];
            f.Rack = (int)s[5];
            f.Motors = Mathf.Clamp((int)s[6], 1, 2);
            f.Wheels = s[7] > 0;
            f.Hp = s[8];
            f.Pos.y = f.Ground(f.Pos) + f.Bottom;
        }
        _saved = null;
    }

    public static void Clear()
    {
        Ride.Off(false);
        Ride.Reset();
        View.Reset();
        foreach (var f in All) f.Destroy();
        All.Clear();
        Fx.Clear();
        if (_ui) Object.Destroy(_ui.gameObject);
        _ui = null;
        _focus = default;
    }

    // ---------------------------------------------------------------- save

    public static Data Save()
    {
        var d = new Data();
        if (Core.Client) return d;
        foreach (var f in All)
        {
            // A flyer in the air is put down where it was over.
            var p = f.Pos;
            p.y = f.Ground(p) + f.Bottom;
            d.Flyers.Add(new[] { p.x, p.y, p.z, f.Yaw, f.Charge, f.Rack, f.Motors, f.Wheels ? 1 : 0, f.Hp });
        }
        if (d.Flyers.Count == 0 && _saved != null) return _saved;
        return d;
    }

    public static void Load(Data d)
    {
        _saved = d;
        if (Core.InGame && Core.Host && All.Count == 0) Enter();
    }

    // ---------------------------------------------------------------- what players do (decided by the host)

    public static bool Do(Plane f, Net.Kind kind, int arg, ulong who)
    {
        switch (kind)
        {
            case Net.Kind.Board:
            {
                if (arg < 0 || arg >= f.Spots.Length || f.Spots[arg] != 0) return false;
                var was = f.SpotOf(who);
                if (was >= 0) f.Spots[was] = 0;
                f.Spots[arg] = who;
                break;
            }
            case Net.Kind.Leave:
            {
                var was = f.SpotOf(who);
                if (was < 0) return false;
                f.Spots[was] = 0;
                if (was == 0) { f.PitchIn = f.TurnIn = f.ThrottleIn = 0; }
                break;
            }
            case Net.Kind.Charge:
                if (f.Charge > f.Cap - 0.5f) return false;
                f.Charge = Mathf.Min(f.Cap, f.Charge + arg);
                break;
            case Net.Kind.Upgrade:
                switch (arg)
                {
                    case Net.RackUp when f.Rack < Plane.Racks - 1: f.Rack++; break;
                    case Net.MotorUp when f.Motors < 2: f.Motors = 2; break;
                    case Net.WheelsUp when !f.Wheels:
                        f.Wheels = true;
                        if (f.Grounded) f.Pos.y += Plane.WheelDrop;
                        break;
                    default: return false;
                }
                break;
            case Net.Kind.Repair:
                if (f.Hp >= 100) return false;
                f.Hp = Mathf.Min(100, f.Hp + Mathf.Max(1, arg));
                break;
            case Net.Kind.Hurt:
                f.Hp = Mathf.Max(0, f.Hp - Mathf.Max(1, arg));
                break;
        }
        Seated(f);
        return true;
    }

    // Who sits where changed: the local player goes where the host says.
    public static void Seated(Plane f)
    {
        var mine = f.SpotOf(Core.Me);
        if (mine >= 0)
        {
            if ((Ride.F != f || Ride.Spot != mine) && !Ride.JustLeft(f)) Ride.Board(f, mine);
        }
        else if (Ride.F == f) Ride.Off(true);
    }

    // ---------------------------------------------------------------- every frame

    public static void Tick()
    {
        var dt = Time.deltaTime;
        if (!Core.Ds) Ride.Tick();
        foreach (var f in All)
        {
            if (!f.Root) continue;
            if (f.Mine)
            {
                // A flyer nobody sits in and that rests on the ground costs nothing.
                if (f.Spots[0] == 0 && f.Grounded && f.Speed < 0.05f && f.Throttle <= 0 && f.Spin <= 0) { f.Vel = Vector3.zero; continue; }
                f.Simulate(dt);
                if (Core.Online && Time.time >= f.NextPose)
                {
                    var busy = !f.Grounded || f.Speed > 0.1f || f.Throttle > 0;
                    f.NextPose = Time.time + (busy ? 1 / 15f : 1);
                    Net.Pose(f);
                }
            }
            else f.Follow(dt);
        }
        if (Core.Host && Core.Online && Time.time > _nextCheck)
        {
            // A player who left the game leaves their seat.
            _nextCheck = Time.time + 1;
            foreach (var f in All)
            {
                var changed = false;
                for (var i = 0; i < f.Spots.Length; i++)
                    if (f.Spots[i] != 0 && f.Spots[i] != Core.Me && !Core.PlayerById(f.Spots[i])) { f.Spots[i] = 0; changed = true; }
                if (changed) Net.State(f);
            }
        }
        if (Core.Ds) return;
        if (Time.time >= _nextFocus) Focus();
        var map = Sons.Input.InputSystem.InputMapping.@default;
        if (_focus.Do != null && LocalPlayer.IsInWorld && map.Take.WasPressedThisFrame())
        {
            var act = _focus.Do;
            _focus = default;
            Core.Safe(act);
            _nextFocus = 0;
        }
    }

    public static void Late()
    {
        var dt = Time.deltaTime;
        foreach (var f in All)
        {
            f.Show(dt);
            if (!Core.Ds) Ride.Others(f);
        }
        if (Core.Ds) return;
        Ride.Late();
        View.Late();
    }

    // ---------------------------------------------------------------- the prompt

    static string Title(int item) => Sons.Items.Core.ItemDatabaseManager.ItemById(item)?._uiData?.GetTitleLocalized() ?? item.ToString();

    static string Costs((int item, int n)[] cost) => string.Join(", ", cost.Select(c => $"{c.n} {Title(c.item)}"));

    static bool Has((int item, int n)[] cost)
    {
        var inv = LocalPlayer.Inventory;
        return inv && cost.All(c => inv.AmountOf(c.item, true, false) >= c.n);
    }

    static void Pay((int item, int n)[] cost)
    {
        var inv = LocalPlayer.Inventory;
        foreach (var (item, n) in cost) inv.RemoveItem(item, n, false, false, false, null, false);
    }

    static void Focus()
    {
        _nextFocus = Time.time + 0.1f;
        var best = default(Option);
        var cam = LocalPlayer.MainCamTr;
        if (LocalPlayer.IsInWorld && cam && All.Count > 0 && !View.Chasing)
        {
            var eye = cam.position;
            var look = cam.forward;
            var score = 0.8f;
            void Offer(Vector3 at, string text, int icon, Action act, float reach = 3.2f)
            {
                var to = at - eye;
                var d = to.magnitude;
                if (d > reach || d < 0.05f) return;
                var s = Vector3.Dot(to / d, look);
                if (s <= score) return;
                score = s;
                best = new Option { At = at, Text = text, Icon = icon, Do = act };
            }
            var inv = LocalPlayer.Inventory;
            foreach (var f in All)
            {
                if (!f.Root || (f.Pos - eye).sqrMagnitude > 20 * 20) continue;
                var aboard = Ride.F == f;
                var still = f.Grounded && f.Speed < 1.5f;
                if (aboard)
                {
                    if (still) Offer(f.SeatPos(Ride.Spot) + f.Rot * new Vector3(Ride.Spot == 0 ? -0.8f : 0.8f, 0.9f, 0.4f), Lang.T(Lang.GetOff), -1, () => { Ride.Off(true); Net.Leave(f); });
                    continue;
                }
                if (Ride.F != null || !still) continue;
                // Climb aboard: the controls, or the seat beside them.
                for (var i = 0; i < 2; i++)
                    if (f.Spots[i] == 0 && !Ride.StuckInWingsuit()) { var seat = i; Offer(f.SeatPos(i) + f.Rot * new Vector3(0, 0.9f, 0.1f), Lang.T(i == 0 ? Lang.Fly : Lang.RideAlong), -1, () => Ride.Climb(f, seat)); }
                // Batteries into the box.
                var rack = f.RackPos;
                if (f.Charge <= f.Cap - 0.5f && inv && inv.AmountOf(Model.Battery, true, false) > 0)
                    Offer(rack, $"{Lang.T(Lang.AddBattery)} ({Mathf.CeilToInt(f.Charge - 0.001f)}/{f.Cap})", Model.Battery, () =>
                    {
                        if (inv.AmountOf(Model.Battery, true, false) <= 0) return;
                        inv.RemoveItem(Model.Battery, 1, false, false, false, null, false);
                        Net.Act(f, Net.Kind.Charge, 1);
                        Fx.Click(f, rack);
                    });
                else if (f.Charge <= f.Cap - 0.5f) Offer(rack, $"{Lang.T(Lang.AddBattery)} ({Mathf.CeilToInt(f.Charge - 0.001f)}/{f.Cap} · {Lang.T(Lang.NoBattery)})", Model.Battery, null);
                // Upgrades, each where it goes.
                if (f.Rack < Plane.Racks - 1) Upgrade(f, rack + f.Rot * new Vector3(0.25f, 0, -0.3f), Lang.BiggerBox, RackCost[f.Rack], Net.RackUp, Model.Battery);
                if (f.Motors < 2) Upgrade(f, f.MotorPos + f.Rot * new Vector3(0, 0, 0.5f), Lang.SecondMotor, MotorCost, Net.MotorUp, Model.TechMesh);
                if (!f.Wheels) Upgrade(f, f.SkidPos, Lang.FitWheels, WheelCost, Net.WheelsUp, Model.Stick);
                // Mending: a roll of tape a quarter of it.
                if (f.Hp < 100)
                {
                    var at = f.Root.TransformPoint(new Vector3(-2.8f, Plane.LowY + 0.5f, 0.6f));
                    var text = $"{Lang.T(Lang.Repair)} ({Mathf.RoundToInt(f.Hp)}%)";
                    if (inv && inv.AmountOf(Model.Tape, true, false) > 0)
                        Offer(at, text, Model.Tape, () =>
                        {
                            if (inv.AmountOf(Model.Tape, true, false) <= 0) return;
                            inv.RemoveItem(Model.Tape, 1, false, false, false, null, false);
                            Net.Act(f, Net.Kind.Repair, RepairHp);
                            Fx.Mend(f, at);
                        }, 4.5f);
                    else Offer(at, text, Model.Tape, null, 4.5f);
                }
            }

            void Upgrade(Plane f, Vector3 at, int name, (int item, int n)[] cost, int which, int icon)
            {
                var ready = Has(cost);
                Offer(at, $"{Lang.T(name)} ({Costs(cost)})", icon, ready ? () =>
                {
                    if (!Has(cost)) return;
                    Pay(cost);
                    Net.Act(f, Net.Kind.Upgrade, which);
                    Fx.Fitted(f, at);
                } : null, 3.6f);
            }
        }
        _focus = best;
        Prompt(ref _ui, best.At, best.Icon, best.Text);
    }

    // ---------------------------------------------------------------- the game's own key prompt

    static Texture _grab;
    static bool _grabSearched;

    static Texture Icon(int item)
    {
        if (item > 0) return Sons.Items.Core.ItemDatabaseManager.ItemById(item)?._uiData?._icon;
        if (!_grabSearched)
        {
            _grabSearched = true;
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
                if (t.name == "GrabIcon") { _grab = t; break; }
        }
        return _grab;
    }

    static void Prompt(ref Transform ui, Vector3 at, int item, string text)
    {
        var show = text != null;
        if (!ui)
        {
            if (!show) return;
            ui = SonsUiTools.CreateLinkUi(null, "screen.interact", 4.5f, true);
        }
        if (show)
        {
            var l = ui.GetComponent<LinkUiElement>();
            var icon = Icon(item);
            if (l._texture != icon || l._text != text)
            {
                ui.gameObject.SetActive(false);
                l.SetApplyTexture(true);
                l.SetTexture(icon);
                l._applyText = true;
                l.SetText(text);
            }
            ui.position = at;
        }
        if (ui.gameObject.activeSelf != show) ui.gameObject.SetActive(show);
    }
}
