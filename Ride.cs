using TheForest.Utils;
using UnityEngine.InputSystem;

namespace WrightFlyer;

// The local player in a seat: held there, turned with the flyer, flying it from the controls, and leaving again
// (stepping off on the ground, or jumping out in the air, with a wingsuit if they have one).
public static class Ride
{
    public static Plane F;
    public static int Spot = -1;
    static Rigidbody _body;
    public static Rigidbody Body => _body ? _body : _body = LocalPlayer.FpCharacter ? LocalPlayer.FpCharacter.GetComponent<Rigidbody>() : null;
    static readonly List<(Collider mine, Collider its)> _ignored = new();
    static bool _held;
    static RigidbodyInterpolation _interp;
    static float _boardAt, _leftAt = -10, _lastYaw, _deployAt = -1, _restoreAt = -1;
    static Plane _leftFrom;
    static Vector3 _cameFrom;
    static string _pose;
    static int _layer = -1;
    // Tests fly without a keyboard: (pitch, turn, throttle).
    public static (float pitch, float turn, float throttle)? Auto;

    public static bool Aboard => F != null;
    public static bool Pilot => F != null && Spot == 0;

    public static bool IsPlayer(Collider c) => c && LocalPlayer.Transform && c.transform.IsChildOf(LocalPlayer.Transform);

    // Just left this flyer: the host may not know yet, so do not sit back down on its say-so.
    public static bool JustLeft(Plane f) => f == _leftFrom && Time.time - _leftAt < 2.5f;

    public static void Climb(Plane f, int seat) => Net.Board(f, seat);

    public static void Board(Plane f, int spot)
    {
        if (F == f && Spot == spot) return;
        // Caught gliding in a wingsuit: the suit folds as they take the seat.
        FoldWingsuit();
        if (F != null && F != f) Off(false);
        var moving = F == f;
        F = f;
        Spot = spot;
        _boardAt = moving ? Time.time - 1 : Time.time;
        _cameFrom = LocalPlayer.Transform.position;
        _lastYaw = f.Yaw;
        if (!_body && LocalPlayer.FpCharacter) _body = LocalPlayer.FpCharacter.GetComponent<Rigidbody>();
        if (!moving) Ignore(f, true);
        Hold(true);
        // Hands on the levers at the controls; holding on beside them.
        if (spot == 0) try { LocalPlayer.Inventory.StashHeldItems(false, true); } catch (Exception e) { Core.Err(e); }
        Pose(spot == 0 ? "DrivingGolfCart" : "PassengerGolfCart");
        Face(f.Rot * Vector3.forward);
        Fx.Seat(f);
        Legend.Pulse();
        View.Boarded(spot == 0);
    }

    static void Ignore(Plane f, bool on)
    {
        if (!on)
        {
            foreach (var (mine, its) in _ignored) if (mine && its) Physics.IgnoreCollision(mine, its, false);
            _ignored.Clear();
            return;
        }
        foreach (var mine in LocalPlayer.Transform.GetComponentsInChildren<Collider>(true))
        {
            if (!mine || mine.isTrigger) continue;
            foreach (var its in f.Solids)
            {
                if (!its) continue;
                Physics.IgnoreCollision(mine, its, true);
                _ignored.Add((mine, its));
            }
        }
    }

    // Sat down facing the way the seat faces (the head stays free to look around).
    static void Face(Vector3 dir)
    {
        try
        {
            foreach (var r in LocalPlayer.Transform.GetComponentsInChildren<SimpleMouseRotator>(true))
            {
                if (r.transform == LocalPlayer.Transform) r.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0);
                else r.transform.localRotation = Quaternion.identity;
                r._originalRotation = Quaternion.identity;
                r.GrabCurrentRotation();
            }
        }
        catch (Exception e) { Core.Err(e); }
    }

    static void Pose(string name)
    {
        var an = LocalPlayer.Animator;
        if (!an) return;
        if (_pose != null) an.SetBool(_pose, false);
        _pose = name;
        if (_layer < 0) _layer = an.GetLayerIndex("fullBodyActions");
        if (name != null) an.SetBool(name, true);
        else if (_layer >= 0) an.SetLayerWeight(_layer, 0);
    }

    // Out of the seat. place: set down beside the flyer (stepping off); otherwise the caller puts the player somewhere.
    public static void Off(bool place, Vector3? fling = null)
    {
        var f = F;
        if (f == null) return;
        var spot = Spot;
        F = null;
        Spot = -1;
        _leftFrom = f;
        _leftAt = Time.time;
        Hold(false);
        Pose(null);
        View.Left();
        if (fling == null) Ignore(f, false);
        else _restoreAt = Time.time + 1.5f;
        if (!LocalPlayer.Transform) return;
        if (place && f.Root)
        {
            // In front of the wing, by the seat.
            var p = f.Root.TransformPoint(Plane.SeatAt[Mathf.Clamp(spot, 0, 1)] + new Vector3(0, 0, 1.1f));
            p.y = Mathf.Max(Core.Ground(p), f.Ground(p)) + 0.15f;
            LocalPlayer.Transform.position = p;
            if (_body) { _body.position = p; _body.velocity = Vector3.zero; }
        }
        if (fling is { } v && _body) _body.velocity = v;
        Fx.Seat(f);
    }

    // Held by the seat, not by physics: no gravity, a kinematic body, no smoothing between physics steps.
    public static void Hold(bool on)
    {
        if (on == _held) return;
        _held = on;
        try
        {
            var fp = LocalPlayer.FpCharacter;
            if (fp)
            {
                fp.SetDisabledGravity(on);
                fp.fallShakeBlock = on;
            }
            if (!_body) return;
            if (on)
            {
                _interp = _body.interpolation;
                _body.velocity = Vector3.zero;
                _body.isKinematic = true;
                _body.interpolation = RigidbodyInterpolation.None;
            }
            else
            {
                _body.isKinematic = false;
                _body.interpolation = _interp;
                _body.velocity = Vector3.zero;
            }
        }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Reset()
    {
        _held = false;
        F = null;
        Spot = -1;
        _ignored.Clear();
        _body = null;
        _pose = null;
        _deployAt = _restoreAt = -1;
    }

    static float Axis(InputAction a, Key neg, Key pos)
    {
        try { return Mathf.Clamp(a.ReadValue<float>(), -1, 1); }
        catch
        {
            var kb = Keyboard.current;
            if (kb == null) return 0;
            return (kb[pos].isPressed ? 1 : 0) - (kb[neg].isPressed ? 1 : 0);
        }
    }

    // Input, every frame.
    public static void Tick()
    {
        Wingsuit();
        if (_restoreAt > 0 && Time.time > _restoreAt && _leftFrom != null) { _restoreAt = -1; Ignore(_leftFrom, false); }
        var f = F;
        if (f == null) return;
        if (!f.Root || !LocalPlayer.Transform) { Off(false); return; }
        var map = Sons.Input.InputSystem.InputMapping.@default;
        var free = LocalPlayer.IsInWorld;
        if (LocalPlayer.Vitals && LocalPlayer.Vitals.GetHealth() <= 0)
        {
            Off(true);
            Net.Leave(f);
            return;
        }
        if (free && View.KeyPressed()) View.Toggle();
        if (free && Time.time - _boardAt > 0.4f && map.Jump.WasPressedThisFrame())
        {
            JumpOff(f);
            return;
        }
        if (Spot != 0)
        {
            // Nobody flying: the passenger slides over to the controls (the host settles who gets the seat).
            if (free && f.Spots[0] == 0 && Time.time - _boardAt > 0.4f && map.Take.WasPressedThisFrame()) Net.Board(f, 0);
            return;
        }
        float pitch, turn, throttle;
        if (Auto is { } a) (pitch, turn, throttle) = a;
        else
        {
            pitch = free ? -Axis(map.Vertical, Key.S, Key.W) * (Config.Invert ? -1 : 1) : 0;
            turn = free ? Axis(map.Horizontal, Key.A, Key.D) : 0;
            throttle = free ? (map.Run.IsPressed() ? 1 : 0) - (map.Crouch.IsPressed() ? 1 : 0) : 0;
        }
        if (throttle != 0 && f.ThrottleIn == 0) Legend.Pulse(false);
        f.PitchIn = pitch;
        f.TurnIn = turn;
        f.ThrottleIn = throttle;
    }

    static void JumpOff(Plane f)
    {
        if (f.Grounded && f.Speed < 3) { Off(true); Net.Leave(f); return; }
        // Out under the wing with the flyer's speed and a push down and to the side.
        var side = (Spot == 0 ? -1 : 1) * 0.6f;
        var v = f.Vel + f.Rot * new Vector3(side * 2, -2.5f, 0);
        var from = f.Root.TransformPoint(Plane.SeatAt[Spot] + new Vector3(side, -1.3f, 0.2f));
        Off(false, v);
        LocalPlayer.Transform.position = from;
        if (_body) { _body.position = from; _body.velocity = v; }
        Net.Leave(f);
        Fx.Jump(f);
        // With a wingsuit on, it opens as soon as they are clear.
        if (!f.Grounded) _deployAt = Time.time + 0.3f;
    }

    static Dictionary<string, object> WingsuitApi => AppDomain.CurrentDomain.GetData("wingsuit.api") as Dictionary<string, object>;

    // In a wingsuit right now, with no way to fold it from here (an older Wingsuit): no seat until they land.
    public static bool StuckInWingsuit()
    {
        try { return WingsuitApi is { } api && api["Flying"] is Func<bool> flying && flying() && !api.ContainsKey("Fold"); }
        catch { return false; }
    }

    static void FoldWingsuit()
    {
        try
        {
            if (WingsuitApi is { } api && api["Flying"] is Func<bool> flying && flying() && api.TryGetValue("Fold", out var fold) && fold is Action a) a();
        }
        catch (Exception e) { Core.Err(e); }
    }

    // The Wingsuit mod's suit, opened with the speed they jumped out at.
    static void Wingsuit()
    {
        if (_deployAt < 0 || Time.time < _deployAt) return;
        if (Time.time > _deployAt + 1.5f || F != null) { _deployAt = -1; return; }
        try
        {
            if (AppDomain.CurrentDomain.GetData("wingsuit.api") is not Dictionary<string, object> api) { _deployAt = -1; return; }
            if (api["HasSuit"] is Func<bool> has && !has()) { _deployAt = -1; return; }
            if (api["Flying"] is Func<bool> flying && flying()) { _deployAt = -1; return; }
            var v = Body ? Body.velocity : Vector3.zero;
            if (api["Deploy"] is Func<Vector3, bool> deploy && deploy(v)) { _deployAt = -1; Core.Log("wingsuit opened"); }
        }
        catch (Exception e) { _deployAt = -1; Core.Err(e); }
    }

    // A hard crash: everyone aboard feels it (each machine hurts its own player).
    public static void Bumped(Plane f, float hp)
    {
        if (F != f || !LocalPlayer.Stats) return;
        try { LocalPlayer.Stats.HitFromTrap(Mathf.RoundToInt(Mathf.Clamp(hp * 0.6f, 5, 70))); }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Late()
    {
        var f = F;
        if (f == null || !f.Root || !LocalPlayer.Transform) return;
        var seat = f.SeatPos(Spot);
        // Climbing in takes a moment: a short step up onto the wing, not a jump cut.
        var into = Mathf.SmoothStep(0, 1, (Time.time - _boardAt) / 0.45f);
        if (into < 1) seat = Vector3.Lerp(_cameFrom, seat, into) + Vector3.up * (Mathf.Sin(into * Mathf.PI) * 0.3f);
        if (_body && !_body.isKinematic) { _held = false; Hold(true); }
        LocalPlayer.Transform.position = seat;
        if (_body) _body.position = seat;
        // Turned with the flyer.
        var dy = Mathf.DeltaAngle(_lastYaw, f.Yaw);
        _lastYaw = f.Yaw;
        if (Mathf.Abs(dy) > 0.0001f) LocalPlayer.Transform.Rotate(0, dy, 0, Space.World);
        // The sitting poses live on the game's full-body layer, which is off unless something holds it on.
        var an = LocalPlayer.Animator;
        if (an && _pose != null && _layer >= 0 && an.GetLayerWeight(_layer) < 0.99f) an.SetLayerWeight(_layer, 1);
    }

    // Other players in a seat near me: put where they sit, so nobody trails behind their own flyer.
    public static void Others(Plane f)
    {
        if (!f.Root || !Core.Online) return;
        for (var i = 0; i < f.Spots.Length; i++)
        {
            var s = f.Spots[i];
            if (s == 0 || s == Core.Me) continue;
            var t = Core.PlayerById(s);
            if (!t) continue;
            t.position = f.SeatPos(i);
            t.rotation = Quaternion.Euler(0, f.Yaw, 0);
        }
    }
}
