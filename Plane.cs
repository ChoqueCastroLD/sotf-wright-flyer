using Sons.Weapon;
using TheForest.Utils;

namespace WrightFlyer;

// The numbers that make it fly, public so flyer_tune can change them live.
public static class Tune
{
    // Empty flyer and each rider (kg); wing area (m²) and air density (kg/m³).
    public static float Mass = 300, Rider = 80, Area = 30, Air = 1.2f;
    // Lift: per radian of angle of attack, at none (the wings are cambered), the stall angle (°) and what is left past it.
    public static float LiftSlope = 4.6f, Lift0 = 0.25f, Stall = 15, StallLeft = 0.5f;
    // Drag: all the struts and wires, and the price of lift.
    public static float Drag0 = 0.055f, Induced = 0.075f, SideDrag = 1.6f;
    // Each motor pushes this hard standing still (N), less and less up to the speed its propeller cannot beat (m/s).
    public static float Thrust = 1550, PropSpeed = 34;
    // Handling (°/s): pitch, roll towards the wanted bank, the steepest bank, how fast the nose follows the air, the
    // angle it flies at hands off.
    public static float PitchRate = 48, RollRate = 65, MaxBank = 42, Follow = 1.7f, Trim = 4.5f;
    // On the ground: sliding friction on skids and on wheels, sideways grip, turning (°/s), lifting the nose (° and the
    // speed it takes).
    public static float Brake = 0.38f, SkidGrip = 0.12f, WheelGrip = 0.035f, SideGrip = 4, GroundTurn = 32, Rotate = 11, RotateSpeed = 9;
    // Batteries: seconds of one motor at full throttle per battery; throttle change per second.
    public static float WaterDrag = 0.14f;
    public static float BatterySeconds = 120, ThrottleRate = 0.6f;
    // Touching down faster than this (m/s down) hurts it; hitting something faster than this hurts the riders too.
    public static float SafeTouch = 3, Crash = 9;
    // Above this the air is too thin to climb.
    public static float Ceiling = 700;
}

public class Plane
{
    // Wing span, chord, the lower and upper wing heights above the bottom of the skids, the wheels below them.
    public const float Span = 11, Chord = 1.7f, LowY = 0.8f, HighY = 2.45f, WheelDrop = 0.28f;
    public const int Racks = 3;
    public static readonly int[] RackSize = { 2, 4, 6 };
    // Where the two riders sit (the pilot on the left, as in the 1908 flyer), the battery box, the motors.
    public static Vector3[] SeatAt = { new(-1.15f, 0.42f, 0.42f), new(-0.35f, 0.42f, 0.42f) };
    public static readonly Vector3 RackAt = new(0.95f, LowY + 0.05f, -0.15f), MotorAt = new(0.45f, LowY + 0.05f, -0.45f);
    public static readonly Vector3[] PropAt = { new(-2.2f, 1.62f, -1.35f), new(2.2f, 1.62f, -1.35f) };

    public int Id;
    public Transform Root;
    public readonly Transform[] Props = new Transform[2];
    public readonly List<Transform> Batteries = new();
    public Transform Motor2, WheelSet, Smoke;
    public readonly List<Collider> Solids = new();

    public Vector3 Pos, Vel;
    public Quaternion Rot = Quaternion.identity;
    public float Throttle, Charge, Hp = 100, Nose;
    public int Rack, Motors = 1;
    public bool Wheels, Grounded = true;
    public readonly ulong[] Spots = new ulong[2];
    // The pilot's hands: pitch (+ nose up), turn (+ right).
    public float PitchIn, TurnIn, ThrottleIn;

    // Seen from another machine: the last pose heard.
    public Vector3 HeardPos, HeardVel;
    public Quaternion HeardRot = Quaternion.identity;
    public float HeardAt = -1, NextPose, PropTurn, Spin;
    float _lifting;
    float _rayAt = -1, _rayGround = -1e9f, _bumpAt;
    Vector3 _rayPos;
    static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<RaycastHit> _hits = new(32);

    public int Cap => RackSize[Mathf.Clamp(Rack, 0, Racks - 1)];
    public bool Wrecked => Hp <= 0;
    public bool Powered => Charge > 0.0001f && !Wrecked;
    public int Riders => Spots.Count(s => s != 0);
    public float Speed => Vel.magnitude;
    public float Bottom => Wheels ? WheelDrop : 0;
    public float Agl => Pos.y - Bottom - Ground(Pos);
    public Vector3 SeatPos(int i) => Root ? Root.TransformPoint(SeatAt[i]) : Pos;
    public Vector3 RackPos => Root ? Root.TransformPoint(RackAt + Vector3.up * 0.25f) : Pos;
    public Vector3 MotorPos => Root ? Root.TransformPoint(MotorAt + new Vector3(0, 0.35f, 0)) : Pos;
    public Vector3 SkidPos => Root ? Root.TransformPoint(new Vector3(0.9f, 0.35f, 1.6f)) : Pos;
    public float Bank => Mathf.DeltaAngle(0, Rot.eulerAngles.z);
    public float Pitch => -Mathf.DeltaAngle(0, Rot.eulerAngles.x);
    public float Yaw => Rot.eulerAngles.y;

    // Whoever sits at the controls flies it; with nobody there, the host.
    public bool Mine => Spots[0] != 0 ? Spots[0] == Core.Me : Core.Host;

    public int SpotOf(ulong id)
    {
        for (var i = 0; i < Spots.Length; i++) if (Spots[i] == id) return i;
        return -1;
    }

    // ---------------------------------------------------------------- model

    public void Build()
    {
        Root = new GameObject("WrightFlyer" + Id).transform;
        Root.position = Pos;
        Root.rotation = Rot;
        Model.Frame(Root, false);
        Model.Motor(Root, MotorAt, false);
        Motor2 = Model.Motor(Root, MotorAt + new Vector3(-0.0f, 0, 0.55f), false);
        Model.Rack(Root, this);
        for (var i = 0; i < 2; i++) Props[i] = Model.Prop(Root, PropAt[i], i == 0, false);
        WheelSet = Model.WheelSet(Root);
        // Solid to stand on and bump into (riders do not bump into it: see Ride).
        var body = Root.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        var layer = LayerMask.NameToLayer("Prop");
        void Box(Vector3 c, Vector3 size)
        {
            var go = new GameObject("Solid") { layer = layer < 0 ? 0 : layer };
            go.transform.SetParent(Root, false);
            go.transform.localPosition = c;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            Solids.Add(box);
        }
        Box(new Vector3(0, LowY, 0), new Vector3(Span, 0.12f, Chord));
        Box(new Vector3(0, HighY, 0), new Vector3(Span, 0.12f, Chord));
        Box(new Vector3(0, 0.3f, 1), new Vector3(1.9f, 0.5f, 4.5f));
        MakeHitbox();
        Fx.Attach(this);
        Show(0);
    }

    // The game's own kind of hit box: bullets, arrows, blades and blasts land on it.
    void MakeHitbox()
    {
        try
        {
            var go = new GameObject("FlyerHitbox");
            go.SetActive(false);
            var l = LayerMask.NameToLayer("ImpactDetect");
            if (l >= 0) go.layer = l;
            go.transform.SetParent(Root, false);
            go.transform.localPosition = new Vector3(0, (LowY + HighY) / 2, 0.3f);
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(Span, HighY - LowY + 0.3f, Chord + 1.2f);
            var node = go.AddComponent<DamageNode>();
            node._collider = col;
            go.SetActive(true);
            var self = this;
            node.RegisterImpactCallback((Action<IImpactSender, IImpactData>)((_, data) => self.Shot(data)));
        }
        catch (Exception e) { Core.Err(e); }
    }

    void Shot(IImpactData data)
    {
        try
        {
            if (data == null || Wrecked) return;
            var dmg = Mathf.Max(data.OriginalRawDamage, data.RemainingRawDamage);
            if (dmg <= 0) return;
            // A blast wrecks most of it; a shot, an arrow or a blade tears a little.
            Net.Hurt(this, dmg >= 60 ? 45 : Mathf.Clamp(Mathf.RoundToInt(dmg * 0.2f), 2, 15));
        }
        catch (Exception e) { Core.Err(e); }
    }

    public void Destroy()
    {
        Fx.Detach(this);
        if (Root) Object.Destroy(Root.gameObject);
        Root = null;
    }

    // ---------------------------------------------------------------- flight (on the machine that flies it)

    public static float Sea = float.NaN;

    // The ground (or the sea, or a roof) under a point.
    public float Ground(Vector3 p)
    {
        if (float.IsNaN(Sea))
        {
            try { Sea = Sons.Physics.WaterUtilities.GetSeaLevel(); }
            catch { Sea = 0; }
        }
        var g = Mathf.Max(Core.Ground(p), Sea - 0.3f);
        if (Time.time - _rayAt > 0.1f || (p - _rayPos).sqrMagnitude > 1)
        {
            _rayAt = Time.time;
            _rayPos = p;
            _rayGround = -1e9f;
            var n = Physics.RaycastNonAlloc(p + Vector3.up * 3, Vector3.down, _hits, 40, Fx.Solid, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.collider && !h.collider.transform.IsChildOf(Root) && h.point.y > _rayGround && !Ride.IsPlayer(h.collider)) _rayGround = h.point.y;
            }
        }
        return Mathf.Max(g, _rayGround);
    }

    public bool OnWater => Pos.y - Bottom <= Sea + 0.05f && Core.Ground(Pos) < Sea - 0.3f;

    static float Lift(float alpha)
    {
        var a = Mathf.Abs(alpha);
        var cl = a <= Tune.Stall
            ? Tune.LiftSlope * a * Mathf.Deg2Rad
            : Tune.LiftSlope * Tune.Stall * Mathf.Deg2Rad * Mathf.Lerp(1, Tune.StallLeft, Mathf.Clamp01((a - Tune.Stall) / 6));
        return Tune.Lift0 + Mathf.Sign(alpha) * cl;
    }

    public void Simulate(float dt)
    {
        if (dt <= 0) return;
        dt = Mathf.Min(dt, 0.1f);
        var steps = dt > 0.025f ? 2 : 1;
        for (var i = 0; i < steps; i++) Step(dt / steps);
    }

    void Step(float dt)
    {
        var piloted = Spots[0] != 0;
        // The throttle lever moves at a pace; without power or a pilot the motors wind down.
        var want = piloted && Powered ? Mathf.Clamp01(Throttle + ThrottleIn * Tune.ThrottleRate * dt) : 0;
        Throttle = Mathf.MoveTowards(Throttle, want, Powered && piloted ? 10 : dt * 0.8f);
        if (Powered) Charge = Mathf.Max(0, Charge - Throttle * Motors * dt / Tune.BatterySeconds);
        var mass = Tune.Mass + Riders * Tune.Rider;
        var fwd = Rot * Vector3.forward;
        var up = Rot * Vector3.up;
        var right = Rot * Vector3.right;
        var speed = Vel.magnitude;
        var force = Vector3.down * mass * 9.81f;
        var alpha = 0f;
        var cl = 0f;
        if (speed > 0.5f)
        {
            var vd = Vel / speed;
            alpha = Mathf.Atan2(-Vector3.Dot(vd, up), Mathf.Max(0.05f, Vector3.Dot(vd, fwd))) * Mathf.Rad2Deg;
            // (Thinner air up high, and a wreck that has lost its wings.)
            var thin = Mathf.Clamp01(1 - (Pos.y - Tune.Ceiling) / 150) * (Wrecked ? 0.25f : 1);
            var q = 0.5f * Tune.Air * speed * speed * Tune.Area * thin;
            cl = Lift(alpha);
            var liftDir = Vector3.Cross(vd, right).normalized;
            force += liftDir * (q * cl);
            force -= vd * (q * (Tune.Drag0 + Tune.Induced * cl * cl) / Mathf.Max(0.25f, thin));
            // Slipping sideways, the wings and rudders push back.
            force -= right * (Vector3.Dot(Vel, right) * Tune.SideDrag * speed * Tune.Area * 0.5f);
        }
        if (Throttle > 0)
        {
            var along = Mathf.Max(0, Vector3.Dot(Vel, fwd));
            force += fwd * (Tune.Thrust * Motors * Throttle * Mathf.Clamp01(1 - along / Tune.PropSpeed));
        }
        Vel += force / mass * dt;
        if (Grounded) OnGround(dt, mass);
        else InAir(dt, speed, alpha);
        Move(dt);
    }

    void InAir(float dt, float speed, float alpha)
    {
        var auth = Mathf.Clamp01((speed - 2) / 10) * (Wrecked ? 0.2f : 1);
        // The elevator: pitch, kept within a sane climb or dive.
        var pitch = Pitch;
        var p = PitchIn;
        if (pitch > 50 && p > 0 || pitch < -55 && p < 0) p = 0;
        Rot *= Quaternion.Euler(-p * Tune.PitchRate * auth * dt, 0, 0);
        // The wing warping: bank towards what the pilot asks, level again on its own.
        var target = -TurnIn * Tune.MaxBank;
        var roll = Mathf.Clamp((target - Bank) * 2.5f, -Tune.RollRate, Tune.RollRate) * auth;
        Rot *= Quaternion.Euler(0, 0, roll * dt);
        // The nose follows the air (a little above it, hands off): the turn comes from the banked lift.
        if (speed > 2)
        {
            var lv = Quaternion.Inverse(Rot) * (Vel / speed);
            var yawErr = Mathf.Atan2(lv.x, lv.z) * Mathf.Rad2Deg;
            var k = Tune.Follow * Mathf.Clamp(speed / 15, 0.3f, 2) * dt;
            var nose = Mathf.Abs(PitchIn) > 0.05f ? 0 : alpha - Tune.Trim;
            // (Stalled, the nose drops whatever the pilot does.)
            if (alpha > Tune.Stall) nose = alpha - Tune.Trim;
            Rot *= Quaternion.Euler(nose * k, yawErr * k, 0);
        }
        Rot = Normalize(Rot);
    }

    void OnGround(float dt, float mass)
    {
        // Slides on its skids (rolls on its wheels), never sideways, steered by the rudders in the propeller wash.
        var normal = GroundNormal();
        var fwd = Vector3.ProjectOnPlane(Rot * Vector3.forward, normal).normalized;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;
        var right = Vector3.Cross(normal, fwd);
        var along = Vector3.Dot(Vel, fwd);
        var side = Vector3.Dot(Vel, right);
        var down = Vector3.Dot(Vel, normal);
        var wet = OnWater;
        var grip = wet ? 0.03f : Wheels ? Tune.WheelGrip : Tune.SkidGrip;
        // (Holding the throttle down with the motor already off: the wheel brakes, or the skids dug in.)
        if (!wet && ThrottleIn < -0.5f && Throttle < 0.02f) grip = Mathf.Max(grip, Tune.Brake);
        // (Afloat, the water holds it back harder the faster it goes: a slow paddle to the shore, never a take-off.)
        if (wet) along = Mathf.MoveTowards(along, 0, Tune.WaterDrag * along * along * dt);
        // (The weight on the ground: less and less as the wings take it.)
        var weight = Mathf.Clamp01(1 - Mathf.Max(0, Lift(Nose) * 0.5f * Tune.Air * along * along * Tune.Area) / (mass * 9.81f));
        along = Mathf.MoveTowards(along, 0, grip * 9.81f * weight * dt + (Mathf.Abs(along) < 0.3f && Throttle < 0.05f ? dt : 0));
        side = Mathf.MoveTowards(side, 0, Tune.SideGrip * 9.81f * dt);
        _lifting = down;
        Vel = fwd * along + right * side + normal * Mathf.Max(0, down);
        // Turning on the spot only with the propellers' wash or some speed.
        var turn = TurnIn * Tune.GroundTurn * Mathf.Clamp01(Mathf.Abs(along) / 6 + Throttle * 0.7f);
        fwd = Quaternion.AngleAxis(turn * dt, normal) * fwd;
        // Lifting the nose for take-off, once fast enough.
        var nose = along > Tune.RotateSpeed ? Mathf.Clamp(Nose + PitchIn * 14 * dt, 0, Tune.Rotate) : 0;
        Nose = Mathf.MoveTowards(Nose, nose, dt * (along > Tune.RotateSpeed ? 30 : 12));
        var level = Quaternion.LookRotation(fwd, normal);
        Rot = Quaternion.Slerp(Rot, level * Quaternion.Euler(-Nose, 0, 0), 1 - Mathf.Exp(-12 * dt));
    }

    Vector3 GroundNormal()
    {
        // From the ground under the skids' four corners.
        var f = Rot * Vector3.forward;
        f.y = 0;
        f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        var r = Vector3.Cross(Vector3.up, f);
        float H(Vector3 o) => Ground(Pos + o);
        var a = Pos + f * 2 + Vector3.up * (H(f * 2) - Pos.y);
        var b = Pos - f * 2 + Vector3.up * (H(-f * 2) - Pos.y);
        var c = Pos + r * 1.5f + Vector3.up * (H(r * 1.5f) - Pos.y);
        var d = Pos - r * 1.5f + Vector3.up * (H(-r * 1.5f) - Pos.y);
        var n = Vector3.Cross(c - d, a - b).normalized;
        if (n.y < 0) n = -n;
        return n.y < 0.6f ? Vector3.up : n;
    }

    static Quaternion Normalize(Quaternion q)
    {
        var m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
        return m > 0.0001f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity;
    }

    void Move(float dt)
    {
        var next = Pos + Vel * dt;
        var step = next - Pos;
        // Into a tree, a rock or a roof: the body or a wing tip stops against it.
        if (step.sqrMagnitude > 1e-6f && Root)
        {
            var dir = step.normalized;
            var len = step.magnitude + 0.2f;
            var mid = Pos + Rot * new Vector3(0, 1.5f, 0.3f);
            var tipL = Pos + Rot * new Vector3(-Span / 2 + 0.4f, 1.6f, 0);
            var tipR = Pos + Rot * new Vector3(Span / 2 - 0.4f, 1.6f, 0);
            var nose = Pos + Rot * new Vector3(0, 1.1f, 3.2f);
            if (Block(mid, 1.0f, dir, len, out var n) || Block(nose, 0.45f, dir, len, out n) || Block(tipL, 0.45f, dir, len, out n) || Block(tipR, 0.45f, dir, len, out n))
            {
                var into = -Vector3.Dot(Vel, n);
                if (into > 0)
                {
                    Vel += n * into * 1.15f;
                    Vel *= into > 4 ? 0.55f : 0.9f;
                    Hit(into);
                }
                next = Pos + Vel * dt;
            }
        }
        var g = Ground(next) + Bottom;
        if (next.y <= g + 0.02f)
        {
            if (!Grounded) TouchDown(-Vel.y);
            next.y = g;
            if (Vel.y < 0) Vel.y = 0;
            Grounded = true;
        }
        else if (Grounded && (next.y - g > 0.12f && Vel.y > 0.2f || _lifting > 0.3f))
        {
            // Off the ground (the wings carry it, or it ran off a bump): flying from here on.
            Grounded = false;
            Nose = 0;
        }
        else if (Grounded) next.y = g;
        // A wing tip into the ground while banked.
        var tips = 0;
        if (!Grounded && Root)
            for (var s = -1; s <= 1; s += 2)
            {
                var tip = next + Rot * new Vector3(s * Span / 2, LowY, 0);
                var under = Ground(tip);
                if (tip.y < under + 0.05f)
                {
                    next.y += under + 0.05f - tip.y;
                    // (Rolled back up about its own length, the low wing lifting.)
                    Rot *= Quaternion.Euler(0, 0, s * 25 * dt);
                    if (Time.time > _bumpAt) { Hit(Mathf.Max(4, Speed * 0.6f)); }
                    Vel *= 0.9f;
                    tips++;
                }
            }
        // Slow and on a wing tip (or both, across a slope): it has come to rest there.
        if ((tips > 0 && Speed < 4 || Speed < 1.5f && next.y - Bottom - Ground(next) < 0.8f) && Vel.y <= 0.5f)
        {
            Grounded = true;
            Nose = 0;
            next.y = Mathf.Max(next.y - 0.3f, Ground(next) + Bottom);
        }
        Pos = next;
    }

    bool Block(Vector3 from, float r, Vector3 dir, float len, out Vector3 normal)
    {
        normal = default;
        var n = Physics.SphereCastNonAlloc(from, r, dir, _hits, len, Fx.Solid, QueryTriggerInteraction.Ignore);
        var best = float.MaxValue;
        for (var i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (!h.collider || h.collider.transform.IsChildOf(Root) || Ride.IsPlayer(h.collider) || h.distance <= 0 && h.point == Vector3.zero) continue;
            // (The ground is the skids' business, not a wall.)
            if (h.normal.y > 0.7f && Grounded) continue;
            if (h.distance < best) { best = h.distance; normal = h.normal; }
        }
        return best < float.MaxValue;
    }

    void TouchDown(float down)
    {
        var bank = Mathf.Abs(Bank);
        var hurt = 0f;
        if (down > Tune.SafeTouch) hurt += (down - Tune.SafeTouch) * 12;
        if (bank > 20) hurt += (bank - 20) * 1.2f;
        if (Pitch < -12) hurt += (-Pitch - 12) * 1.5f;
        Fx.Thump(this, down + hurt / 10);
        if (hurt > 1) Damage(hurt, down > Tune.Crash * 0.7f);
    }

    // Struck something this hard (m/s).
    void Hit(float speed)
    {
        if (Time.time < _bumpAt) return;
        _bumpAt = Time.time + 0.6f;
        Fx.Crunch(this, speed);
        if (speed > 3) Damage((speed - 3) * 7, speed > Tune.Crash);
    }

    // Hurt here, on the machine that flies it (the host hears it and tells everyone); riders feel a real crash.
    void Damage(float hp, bool riders)
    {
        Net.Hurt(this, Mathf.CeilToInt(hp));
        if (riders) Ride.Bumped(this, hp);
    }

    // ---------------------------------------------------------------- seen from elsewhere

    public void Follow(float dt)
    {
        if (HeardAt < 0) return;
        var ahead = Mathf.Min(0.4f, Time.time - HeardAt);
        var target = HeardPos + HeardVel * ahead;
        var k = 1 - Mathf.Exp(-12 * dt);
        if ((target - Pos).sqrMagnitude > 30 * 30) Pos = target;
        else Pos = Vector3.Lerp(Pos, target, k);
        Vel = HeardVel;
        Rot = Quaternion.Slerp(Rot, HeardRot, k);
    }

    // ---------------------------------------------------------------- the look

    public void Show(float dt)
    {
        if (!Root) return;
        Root.position = Pos;
        Root.rotation = Rot;
        // The propellers: a blur at full power, winding down slowly.
        Spin = Mathf.MoveTowards(Spin, Throttle > 0.01f ? 0.25f + Throttle * 0.75f : 0, dt * (Throttle > Spin ? 1.2f : 0.35f));
        PropTurn = Mathf.Repeat(PropTurn + Spin * 2400 * dt, 360);
        // (Counter-rotating, as the chains drove them.)
        if (Props[0]) Props[0].localRotation = Quaternion.Euler(0, 0, PropTurn);
        if (Props[1]) Props[1].localRotation = Quaternion.Euler(0, 0, -PropTurn);
        if (Motor2 && Motor2.gameObject.activeSelf != Motors > 1) Motor2.gameObject.SetActive(Motors > 1);
        if (WheelSet && WheelSet.gameObject.activeSelf != Wheels) WheelSet.gameObject.SetActive(Wheels);
        Model.ShowRack(this);
        Fx.Show(this, dt);
    }
}
