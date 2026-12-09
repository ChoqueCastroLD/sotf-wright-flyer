using SonsSdk;
using RedLoader;
namespace WrightFlyer;

// The flyer's pieces, built the same way for the blueprint (each piece one ingredient) and for the real thing: two
// cloth wings braced with struts and rope, the elevator out in front, twin rudders behind, two seats on the lower wing,
// an electric motor driving two pusher propellers, and a box of batteries.
public static class Model
{
    public const int Stick = 392, LogPlank = 395, RopeItem = 403, Cloth = 415, Board = 416, Wire = 418, Tape = 419, Battery = 527, TechMesh = 553;
    const float S = Plane.Span, C = Plane.Chord, Lo = Plane.LowY, Hi = Plane.HighY;
    // The elevator out in front and the rudders behind.
    const float CanardZ = 3.55f, CanardSpan = 4.2f, CanardChord = 0.75f, CanardLo = 1.0f, CanardHi = 1.65f, TailZ = -4.0f;
    static readonly float[] StrutX = { -4.6f, -1.85f, 1.85f, 4.6f };

    static (Mesh, Material, int) Of(Mesh m, Material mat) => (m, mat, Parts.Plank.Layer);

    public static void Frame(Transform root, bool ingredients)
    {
        int I(int item) => ingredients ? item : 0;
        var up = Vector3.up;
        var stick = Parts.Stick;
        // Wings: six cloth panels each over a front and a rear spar.
        foreach (var y in new[] { Lo, Hi })
        {
            for (var i = 0; i < 6; i++)
            {
                var w = S / 6;
                var x = -S / 2 + w * (i + 0.5f);
                Parts.Piece(root, "Wing", Parts.Panel, Parts.Cloth, new Vector3(x, y + 0.02f, 0), Quaternion.identity, new Vector3(w, 1, C), I(Cloth));
            }
            foreach (var z in new[] { C / 2 - 0.08f, -C / 2 + 0.12f })
                for (var s = 0; s < 2; s++)
                {
                    var x0 = s == 0 ? -S / 2 : 0;
                    Parts.Beam(root, stick, new Vector3(x0, y, z), new Vector3(x0 + S / 2, y, z), 0.07f, 0.07f, up, I(Stick));
                }
        }
        // Struts between the wings, front and back, and rope crossed between them.
        foreach (var x in StrutX)
            foreach (var z in new[] { C / 2 - 0.08f, -C / 2 + 0.12f })
                Parts.Beam(root, stick, new Vector3(x, Lo, z), new Vector3(x, Hi, z), 0.06f, 0.06f, Vector3.forward, I(Stick));
        for (var i = 0; i < StrutX.Length - 1; i++)
        {
            if (i == 1) continue;
            foreach (var z in new[] { C / 2 - 0.06f, -C / 2 + 0.1f })
            {
                Parts.Line(root, Parts.Rope, new Vector3(StrutX[i], Lo + 0.05f, z), new Vector3(StrutX[i + 1], Hi - 0.05f, z), 0.018f, I(RopeItem));
                Parts.Line(root, Parts.Rope, new Vector3(StrutX[i], Hi - 0.05f, z), new Vector3(StrutX[i + 1], Lo + 0.05f, z), 0.018f, I(RopeItem));
            }
        }
        // Skids: two runners curving up to the elevator, each held under the wing.
        foreach (var x in new[] { -0.9f, 0.9f })
        {
            Parts.Beam(root, stick, new Vector3(x, 0.05f, -1.3f), new Vector3(x, 0.05f, 2.7f), 0.08f, 0.08f, up, I(Stick));
            Parts.Beam(root, stick, new Vector3(x, 0.05f, 2.6f), new Vector3(x, CanardLo - 0.05f, CanardZ + 0.25f), 0.07f, 0.07f, up, I(Stick));
            Parts.Beam(root, stick, new Vector3(x, 0.08f, 0.6f), new Vector3(x, Lo, -0.2f), 0.06f, 0.06f, Vector3.forward, I(Stick));
            // The outrigger from the upper wing down to the elevator.
            Parts.Beam(root, stick, new Vector3(x, Hi, C / 2 - 0.08f), new Vector3(x, CanardHi, CanardZ), 0.06f, 0.06f, up, I(Stick));
            // Booms back to the rudders.
            Parts.Beam(root, stick, new Vector3(x, Lo, -C / 2 + 0.12f), new Vector3(x * 0.35f, 0.95f, TailZ), 0.055f, 0.055f, up, I(Stick));
            Parts.Beam(root, stick, new Vector3(x, Hi, -C / 2 + 0.12f), new Vector3(x * 0.35f, 2.15f, TailZ), 0.055f, 0.055f, up, I(Stick));
        }
        // The elevator: two small cloth wings one over the other, out in front.
        foreach (var y in new[] { CanardLo, CanardHi })
            for (var s = 0; s < 2; s++)
                Parts.Piece(root, "Elevator", Parts.Panel, Parts.Cloth, new Vector3((s - 0.5f) * CanardSpan / 2, y, CanardZ), Quaternion.identity, new Vector3(CanardSpan / 2, 0.6f, CanardChord), I(Cloth));
        foreach (var x in new[] { -CanardSpan / 2 + 0.1f, CanardSpan / 2 - 0.1f })
            Parts.Beam(root, stick, new Vector3(x, CanardLo, CanardZ), new Vector3(x, CanardHi, CanardZ), 0.045f, 0.045f, Vector3.forward, I(Stick));
        // Twin rudders.
        foreach (var x in new[] { -0.3f, 0.3f })
            Parts.Piece(root, "Rudder", Parts.Panel, Parts.Cloth, new Vector3(x, 1.55f, TailZ - 0.1f), Quaternion.Euler(0, 0, 90), new Vector3(1.3f, 0.3f, 0.75f), I(Cloth));
        // Two plank seats on the lower wing's leading edge.
        foreach (var seat in Plane.SeatAt)
            Parts.Beam(root, Parts.Plank, new Vector3(seat.x, Lo + 0.1f, seat.z - 0.3f), new Vector3(seat.x, Lo + 0.1f, seat.z + 0.18f), 0.42f, 0.06f, up, I(LogPlank));
        if (ingredients) return;
        // (With it: the levers, the foot bar, the chains and shafts to the propellers.)
        var lever = Of(Parts.Tube, Parts.Dark);
        Parts.Line(root, lever, new Vector3(-1.6f, Lo, 0.35f), new Vector3(-1.55f, Lo + 0.75f, 0.5f), 0.045f);
        Parts.Line(root, lever, new Vector3(-0.75f, Lo, 0.35f), new Vector3(-0.78f, Lo + 0.7f, 0.5f), 0.045f);
        Parts.Beam(root, stick, new Vector3(-1.5f, 0.25f, 1.25f), new Vector3(0.2f, 0.25f, 1.25f), 0.05f, 0.05f, up);
        foreach (var p in Plane.PropAt)
        {
            Parts.Line(root, Of(Parts.Tube, Parts.Dark), Plane.MotorAt + new Vector3(0, 0.25f, 0), new Vector3(p.x * 0.3f, p.y, -0.6f), 0.05f);
            Parts.Line(root, Of(Parts.Tube, Parts.Dark), new Vector3(p.x * 0.3f, p.y, -0.6f), p + new Vector3(0, 0, 0.1f), 0.05f);
            Parts.Beam(root, stick, new Vector3(p.x, Hi, -C / 2 + 0.1f), p + new Vector3(0, 0.1f, 0.05f), 0.045f, 0.045f, up);
            Parts.Beam(root, stick, new Vector3(p.x, Lo, -C / 2 + 0.1f), p + new Vector3(0, -0.1f, 0.05f), 0.045f, 0.045f, up);
        }
    }

    // The electric motor: a steel can, two copper coils, a circuit board for the speed control.
    public static Transform Motor(Transform root, Vector3 at, bool ingredients)
    {
        var m = new GameObject("Motor").transform;
        m.SetParent(root, false);
        m.localPosition = at;
        Parts.Piece(m, "Body", Parts.Can, Parts.Metal, new Vector3(0, 0.22f, -0.25f), Quaternion.Euler(90, 0, 0), new Vector3(1.1f, 1, 1.1f), ingredients ? TechMesh : 0);
        Parts.Piece(m, "Coil", Parts.Coil, Parts.Copper, new Vector3(0, 0.22f, -0.05f), Quaternion.Euler(90, 0, 0), Vector3.one * 0.55f, ingredients ? Wire : 0);
        Parts.Piece(m, "Coil", Parts.Coil, Parts.Copper, new Vector3(0, 0.22f, 0.12f), Quaternion.Euler(90, 0, 0), Vector3.one * 0.55f, ingredients ? Wire : 0);
        Parts.Piece(m, "Board", Parts.Box, Parts.Dark, new Vector3(0.28f, 0.06f, -0.05f), Quaternion.identity, new Vector3(0.22f, 0.03f, 0.3f), ingredients ? Board : 0);
        return m;
    }

    // The battery box beside the motor: a plank tray as long as the box holds batteries, and the batteries in it.
    public static void Rack(Transform root, Plane p)
    {
        var tray = Parts.Piece(root, "Tray", Parts.Box, Parts.Wood, Plane.RackAt, Quaternion.identity, new Vector3(0.36f, 0.05f, 1));
        tray.name = "Tray";
        for (var i = 0; i < Plane.RackSize[Plane.Racks - 1]; i++)
        {
            var b = Parts.Piece(root, "Battery", Parts.Box, Parts.Dark, Plane.RackAt + new Vector3(0, 0.11f, 0.5f - 0.17f * (i + 0.5f)), Quaternion.identity, new Vector3(0.24f, 0.16f, 0.14f));
            Parts.Piece(b, "Cap", Parts.Box, Parts.Copper, new Vector3(0, 0.55f, 0), Quaternion.identity, new Vector3(0.5f, 0.12f, 0.4f));
            p.Batteries.Add(b);
        }
    }

    // The tray's length and the batteries that are in it.
    public static void ShowRack(Plane p)
    {
        if (!p.Root) return;
        var cap = p.Cap;
        var tray = p.Root.Find("Tray");
        var len = 0.17f * cap + 0.08f;
        if (tray && Mathf.Abs(tray.localScale.z - len) > 0.001f)
        {
            tray.localScale = new Vector3(0.36f, 0.05f, len);
            tray.localPosition = Plane.RackAt + new Vector3(0, 0, 0.5f - len / 2 + 0.04f);
        }
        var full = Mathf.CeilToInt(p.Charge - 0.001f);
        for (var i = 0; i < p.Batteries.Count; i++)
        {
            var on = i < full && i < cap;
            if (p.Batteries[i] && p.Batteries[i].gameObject.activeSelf != on) p.Batteries[i].gameObject.SetActive(on);
        }
    }

    // A pusher propeller behind the wings, turning about the flyer's length.
    public static Transform Prop(Transform root, Vector3 at, bool left, bool ingredients)
    {
        var hub = new GameObject("Prop").transform;
        hub.SetParent(root, false);
        hub.localPosition = at;
        var blades = Parts.Piece(hub, "Blades", Parts.Blade, Parts.Wood, Vector3.zero, Quaternion.identity, new Vector3(1.3f, left ? 1 : -1, 1), ingredients ? LogPlank : 0);
        Parts.Piece(hub, "Hub", Parts.Can, Parts.Dark, new Vector3(0, 0, -0.08f), Quaternion.Euler(90, 0, 0), new Vector3(0.4f, 0.35f, 0.4f));
        _ = blades;
        return hub;
    }

    // Two bicycle-like wheels under the skids, on an axle.
    public static Transform WheelSet(Transform root)
    {
        var set = new GameObject("Wheels").transform;
        set.SetParent(root, false);
        var y = -Plane.WheelDrop + 0.345f;
        foreach (var x in new[] { -0.9f, 0.9f })
        {
            var w = new GameObject("Wheel").transform;
            w.SetParent(set, false);
            w.localPosition = new Vector3(x, y, 0.55f);
            Parts.Piece(w, "Tyre", Parts.Tyre, Parts.Dark, Vector3.zero, Quaternion.Euler(0, 0, 90), Vector3.one);
            for (var k = 0; k < 4; k++)
            {
                var a = k * 45 * Mathf.Deg2Rad;
                var d = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a)) * 0.3f;
                Parts.Beam(w, Parts.Stick, -d, d, 0.025f, 0.025f, Vector3.right);
            }
            // The fork up to the skid.
            Parts.Line(w, Of(Parts.Tube, Parts.Dark), Vector3.zero, new Vector3(0, 0.3f - y + 0.05f, -0.2f), 0.06f);
        }
        Parts.Line(set, Of(Parts.Tube, Parts.Dark), new Vector3(-0.9f, y, 0.55f), new Vector3(0.9f, y, 0.55f), 0.055f);
        set.gameObject.SetActive(false);
        return set;
    }

    // The blueprint: the whole flyer laid out where it will stand, every piece an ingredient.
    public static GameObject Ghost(string name)
    {
        var root = new GameObject(name);
        var t = root.transform;
        Frame(t, true);
        Motor(t, Plane.MotorAt, true);
        for (var i = 0; i < 2; i++) Prop(t, Plane.PropAt[i], i == 0, true);
        root.DontDestroyOnLoad().HideAndDontSave();
        return root;
    }

    // How much of each item the blueprint takes (for the log, the README and the page).
    public static Dictionary<int, int> Count(GameObject ghost)
    {
        var d = new Dictionary<int, int>();
        foreach (var ing in ghost.GetComponentsInChildren<Sons.Crafting.Structures.StructureCraftingNodeIngredient>(true))
            d[ing._itemId] = d.TryGetValue(ing._itemId, out var n) ? n + 1 : 1;
        return d;
    }
}
