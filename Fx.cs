using TheForest.Utils;

namespace WrightFlyer;

// What a flyer sounds and looks like beyond its pieces: the motor's whine and the propellers' beat, the wind in the
// wires at speed, the creak of the frame, smoke from a damaged motor, bumps and crashes. No words on screen.
public static class Fx
{
    const string Fan = "event:/SotF Events/props/6Fan_Fast", Wind = "event:/ambient/wind/wind_sfx", Creak = "event:/ambient/wind/wind_wood_structure_creaking",
        ClickEv = "event:/SotF Events/UI/UI_Inventory_Click", Soft = "event:/player/foley/body_fall", Hard = "event:/SotF Events/player sounds/Build Sounds/build_destruction_wood",
        Brush = "event:/SotF Events/player sounds/Glider/Glider_Impact", Tie = "event:/SotF Events/player sounds/Crafting/BoneArmour/crafting_boneArmour_tieRope",
        Build = "event:/SotF Events/player sounds/Build Sounds/build_rope", Step = "event:/player/foley/new_pickups/pickup_rope";

    // What a flyer can bump into and stand on: the ground, rocks, trees, buildings.
    static int _solid;
    public static int Solid => _solid != 0 ? _solid : _solid = LayerMask.GetMask("Terrain", "Default", "Prop", "TreeTrunk", "BasicCollider", "Structure") | 1;

    public static float MotorPitch = 0.55f, MotorVolume = 0.9f, WindVolume = 0.7f, SmokeRate = 16, SmokeSize = 5;

    class Look
    {
        public FMOD.Studio.EventInstance Motor, Wind, Creak;
        public Transform Smoke;
    }

    static readonly Dictionary<Plane, Look> _looks = new();
    static GameObject _smokeFx;
    static Material _smokeMat;
    static bool _searched;

    static void Find()
    {
        if (_searched) return;
        _searched = true;
        try
        {
            foreach (var ps in Resources.FindObjectsOfTypeAll<ParticleSystem>())
                if (ps && !ps.gameObject.scene.IsValid() && ps.name == "SmokeParticle" && ps.transform.root.name == "FireSphereParticles") { _smokeFx = ps.gameObject; break; }
            var mat = _smokeFx ? _smokeFx.GetComponent<ParticleSystemRenderer>()?.sharedMaterial : null;
            if (mat)
            {
                _smokeMat = new Material(mat) { name = "FlyerSmoke", hideFlags = HideFlags.HideAndDontSave };
                _smokeMat.SetFloat("_MultiplyAlpha", 1.5f);
                _smokeMat.SetColor("_BaseColor", new Color(0.08f, 0.08f, 0.08f, 1));
                _smokeMat.SetFloat("_FadeStart", 1);
                _smokeMat.SetFloat("_InverseFade", 1);
            }
            Core.Log("fx smoke=" + (bool)_smokeFx);
        }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Clear()
    {
        foreach (var l in _looks.Values) StopSounds(l);
        _looks.Clear();
        _searched = false;
        _smokeFx = null;
    }

    public static void Attach(Plane f)
    {
        Find();
        _looks[f] = new Look();
    }

    public static void Detach(Plane f)
    {
        if (_looks.TryGetValue(f, out var l)) StopSounds(l);
        _looks.Remove(f);
    }

    static void StopSounds(Look l)
    {
        Core.Stop(ref l.Motor);
        Core.Stop(ref l.Wind);
        Core.Stop(ref l.Creak);
    }

    public static void Show(Plane f, float dt)
    {
        if (!_looks.TryGetValue(f, out var l)) return;
        Smoke(ref l.Smoke, f, f.Hp < 40 ? Mathf.Lerp(1, 0.25f, f.Hp / 40) : 0);
        var cam = LocalPlayer.MainCamTr;
        var near = cam && (cam.position - f.Pos).sqrMagnitude < 220 * 220;
        if (!near) { StopSounds(l); return; }
        var at = f.Root.TransformPoint(Plane.MotorAt);
        // A damaged motor stutters.
        var cough = f.Hp < 40 && f.Spin > 0.1f ? Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 4, f.Id) * 2 - 0.4f) : 1;
        Core.Loop(ref l.Motor, Fan, at, f.Spin > 0.02f ? MotorVolume * Mathf.Clamp01(f.Spin * 1.6f) * cough : 0, MotorPitch + f.Spin * 0.7f);
        if (f.Spin <= 0.02f && l.Motor.isValid()) Core.Stop(ref l.Motor);
        var aboard = Ride.F == f;
        var fast = Mathf.Clamp01((f.Speed - 6) / 24);
        Core.Loop(ref l.Wind, Wind, cam.position, aboard ? fast * WindVolume : 0, 0.8f + fast * 0.4f);
        Core.Loop(ref l.Creak, Creak, f.Pos + Vector3.up * 1.5f, aboard && !f.Grounded ? 0.25f + 0.35f * Mathf.Clamp01(Mathf.Abs(f.Bank) / 35) : 0, 1.1f);
    }

    // The game's campfire smoke, dark and trailing behind, from a damaged motor.
    static void Smoke(ref Transform fx, Plane f, float amount)
    {
        if (amount <= 0)
        {
            if (!fx) return;
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Object.Destroy(fx.gameObject, 6);
            fx = null;
            return;
        }
        if (!fx)
        {
            if (!_smokeFx || !f.Root) return;
            try
            {
                var go = Object.Instantiate(_smokeFx, f.Root);
                go.name = "FlyerSmoke";
                go.transform.localPosition = Plane.MotorAt + new Vector3(0, 0.4f, -0.3f);
                go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
                go.transform.localScale = Vector3.one * 0.1f;
                foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    main.loop = true;
                    main.simulationSpace = ParticleSystemSimulationSpace.World;
                    main.startSizeMultiplier = SmokeSize;
                    main.startSpeedMultiplier = 0.5f;
                    main.startLifetimeMultiplier = 5;
                    main.gravityModifierMultiplier = -0.05f;
                    main.maxParticles = 500;
                    if (_smokeMat) ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = _smokeMat;
                    ps.Play(true);
                }
                go.SetActive(true);
                fx = go.transform;
            }
            catch (Exception e) { Core.Err(e); return; }
        }
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(SmokeRate * amount);
        }
    }

    public static void Seat(Plane f) => Core.Sound(Step, f.Pos + Vector3.up, 0.8f, 0.8f);
    public static void Jump(Plane f) => Core.Sound(Step, f.Pos + Vector3.up, 0.8f, 1);
    public static void Click(Plane f, Vector3 at) => Core.Sound(ClickEv, at, 1, 0.8f);
    public static void Mend(Plane f, Vector3 at) => Core.Sound(Tie, at, 1, 1);
    public static void Fitted(Plane f, Vector3 at) => Core.Sound(Build, at, 1, 0.9f);

    public static void Thump(Plane f, float speed)
    {
        Core.Sound(speed > Tune.SafeTouch * 1.6f ? Hard : Soft, f.Pos, Mathf.Clamp01(0.4f + speed / 8), 0.8f);
        Dust(f, speed);
    }

    public static void Crunch(Plane f, float speed)
    {
        Core.Sound(speed > 5 ? Hard : Brush, f.Pos + Vector3.up * 1.5f, Mathf.Clamp01(0.5f + speed / 10), 0.9f);
        Dust(f, speed);
    }

    static void Dust(Plane f, float speed)
    {
        try
        {
            if (speed > 1.5f) Sons.Weapon.ImpactEffectManager.SpawnSplash(Sons.Weapon.ImpactEffectManager.ParticleType.Dirt, f.Pos, Quaternion.LookRotation(Vector3.up), false);
        }
        catch (Exception e) { Core.Err(e); }
    }
}
