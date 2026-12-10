using Sons.Crafting.Structures;

namespace WrightFlyer;

// What the flyer is made of: the game's own meshes and materials (sticks, planks, rope, tarp cloth, metal), and a few
// shapes made here (the cambered wing panels, the propeller blades, the motor can, the wheels). Looked up once.
public static class Parts
{
    public static (Mesh Mesh, Material Mat, int Layer) Stick, Plank, Rope;
    public static Material Metal, Dark, Cloth, Wood, Copper;
    public static Mesh Panel, Blade, Can, Tube, Box, Tyre, Coil;
    public static bool Ready;
    public static float ClothGloss = 0.12f;

    // Unbleached muslin, as the Wrights used.
    public static Color Muslin = new(0.86f, 0.80f, 0.66f);

    static (Mesh, Material, int) Source(StructureCraftingSystem sys, int recipe, string mesh)
    {
        if (!sys._recipeDatabase.TryGetRecipeById(recipe, out var r) || !r || !r._builtPrefab) return default;
        foreach (var f in r._builtPrefab.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh && f.sharedMesh.name == mesh && f.GetComponent<MeshRenderer>() is { } mr) return (f.sharedMesh, mr.sharedMaterial, f.gameObject.layer);
        return default;
    }

    public static bool Find()
    {
        if (Ready) return true;
        if (!StructureCraftingSystem.TryGetInstance(out var sys)) return false;
        Stick = Source(sys, 40, "BranchABMesh");
        Plank = Source(sys, 106, "LogPlankHalfAMesh_LOD0");
        if (!Stick.Mesh || !Plank.Mesh) return false;
        // The climbing rope: the mooring post's rope is the same mesh and material, read straight from its recipe.
        // (Searching every loaded rope component instead cost about 140 ms of the load; kept only as a fallback.)
        Rope = Source(sys, 118, "ClimbRope");
        if (!Rope.Mesh)
        foreach (var g in Resources.FindObjectsOfTypeAll<RopeSetGroundHeight>())
        {
            if (!g || g.gameObject.scene.IsValid() || g.transform.root.name != "ClimbRopeElement") continue;
            foreach (var f in g.transform.root.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh && f.sharedMesh.name == "ClimbRope" && f.GetComponent<MeshRenderer>() is { } mr) Rope = (f.sharedMesh, mr.sharedMaterial, f.gameObject.layer);
            break;
        }
        Material tarp = null, metal = null, steel = null;
        foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
        {
            if (!m || !m.shader) continue;
            switch (m.name)
            {
                case "TarpChromeDoubleSided": tarp = m; break;
                case "Metal": metal ??= m; break;
                case "Steel black": steel ??= m; break;
            }
        }
        if (!Rope.Mesh) Rope = Stick;
        var lit = Plank.Mat;
        Cloth = Keep(new Material(tarp ? tarp : lit) { name = "FlyerCloth" });
        Tint(Cloth, Muslin);
        Cloth.doubleSidedGI = true;
        // (The tarp is shiny plastic; muslin is dull cloth.)
        if (Cloth.HasProperty("_Smoothness")) Cloth.SetFloat("_Smoothness", ClothGloss);
        if (Cloth.HasProperty("_Metallic")) Cloth.SetFloat("_Metallic", 0);
        if (Cloth.HasProperty("_SmoothnessRemapMax")) Cloth.SetFloat("_SmoothnessRemapMax", ClothGloss);
        Metal = Keep(new Material(metal ? metal : lit) { name = "FlyerMetal" });
        if (!metal) Tint(Metal, new Color(0.45f, 0.45f, 0.47f));
        Dark = Keep(new Material(steel ? steel : Metal) { name = "FlyerSteel" });
        Wood = Plank.Mat;
        Copper = Keep(new Material(Metal) { name = "FlyerCopper" });
        Tint(Copper, new Color(0.72f, 0.42f, 0.22f));
        Panel = Keep(Wing(10, 6, 0.06f));
        Blade = Keep(PropBlade());
        Can = Keep(Cylinder(0.16f, 0.5f, 16, true));
        Tube = Keep(Cylinder(0.025f, 1, 8, false));
        Box = Keep(Cube());
        Tyre = Keep(Torus(0.3f, 0.045f, 28, 8));
        Coil = Keep(Torus(0.34f, 0.035f, 24, 8));
        Ready = true;
        Core.Log($"parts: tarp={(bool)tarp} metal={(bool)metal} steel={(bool)steel} rope={Rope.Mesh != Stick.Mesh}");
        return true;
    }

    public static void Tint(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    static T Keep<T>(T o) where T : Object
    {
        o.hideFlags = HideFlags.HideAndDontSave;
        return o;
    }

    // ---------------------------------------------------------------- shapes

    // One wing panel, 1 × 1 (x across, z along the chord, leading edge at +0.5), curved like the Wrights' wings: the
    // highest point a third back, the cloth sagging a little between the ribs.
    static Mesh Wing(int across, int along, float camber)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (var j = 0; j <= along; j++)
            for (var i = 0; i <= across; i++)
            {
                var u = i / (float)across;
                var c = j / (float)along;
                // c from the leading edge (0) to the trailing edge (1).
                var arc = c < 0.33f ? Mathf.Sin(c / 0.33f * Mathf.PI / 2) : Mathf.Cos((c - 0.33f) / 0.67f * Mathf.PI / 2);
                var sag = -0.012f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3)) * Mathf.Sin(c * Mathf.PI);
                verts.Add(new Vector3(u - 0.5f, camber * arc + sag, 0.5f - c));
                uvs.Add(new Vector2(u * 3, c));
            }
        for (var j = 0; j < along; j++)
            for (var i = 0; i < across; i++)
            {
                var a = j * (across + 1) + i;
                var b = a + across + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        var m = new Mesh { name = "FlyerPanel" };
        m.SetVertices(verts.ToArray());
        m.SetUVs(0, uvs.ToArray());
        m.SetTriangles(tris.ToArray(), 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    // Two long thin blades, twisted, along x, turning about z: each a closed, thin, lens-shaped section, so it has a
    // front and a back that both catch the light (and the blueprint's outline).
    static Mesh PropBlade()
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        const int n = 12, ring = 6;
        // The section, chord across (-1..1) and thickness, before the twist.
        var shape = new[] { new Vector2(-1, 0), new Vector2(-0.4f, 1), new Vector2(0.4f, 1), new Vector2(1, 0), new Vector2(0.4f, -1), new Vector2(-0.4f, -1) };
        for (var side = -1; side <= 1; side += 2)
        {
            var start = verts.Count;
            for (var i = 0; i <= n; i++)
            {
                var r = 0.06f + i / (float)n;
                // Wide in the middle of the blade, narrow at the hub and the tip; twisted less towards the tip.
                var w = 0.05f + 0.11f * Mathf.Sin(Mathf.Clamp01(r) * Mathf.PI * 0.9f);
                var t = 0.018f * (1.2f - r * 0.6f);
                var twist = Mathf.Lerp(32, 10, r) * Mathf.Deg2Rad * side;
                var chord = new Vector2(Mathf.Cos(twist), Mathf.Sin(twist));
                var thick = new Vector2(-chord.y, chord.x);
                for (var k = 0; k < ring; k++)
                {
                    var q = chord * (shape[k].x * w) + thick * (shape[k].y * t);
                    verts.Add(new Vector3(side * r, q.x, q.y));
                    uvs.Add(new Vector2(r * 2, k / (float)ring));
                }
            }
            for (var i = 0; i < n; i++)
                for (var k = 0; k < ring; k++)
                {
                    var a = start + i * ring + k;
                    var b = start + i * ring + (k + 1) % ring;
                    var c = a + ring;
                    var d = b + ring;
                    if (side > 0) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                    else { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
                }
            // The tip, closed.
            var tip = start + n * ring;
            for (var k = 1; k < ring - 1; k++)
                if (side > 0) { tris.Add(tip); tris.Add(tip + k + 1); tris.Add(tip + k); }
                else { tris.Add(tip); tris.Add(tip + k); tris.Add(tip + k + 1); }
        }
        var m = new Mesh { name = "FlyerBlade" };
        m.SetVertices(verts.ToArray());
        m.SetUVs(0, uvs.ToArray());
        m.SetTriangles(tris.ToArray(), 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    static Mesh Cube()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        void Face(Vector3 n, Vector3 u, Vector3 v)
        {
            var s = verts.Count;
            var c = n * 0.5f;
            verts.Add(c - u * 0.5f - v * 0.5f);
            verts.Add(c + u * 0.5f - v * 0.5f);
            verts.Add(c + u * 0.5f + v * 0.5f);
            verts.Add(c - u * 0.5f + v * 0.5f);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
            tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
        }
        Face(Vector3.up, Vector3.right, Vector3.forward);
        Face(Vector3.down, Vector3.forward, Vector3.right);
        Face(Vector3.right, Vector3.forward, Vector3.up);
        Face(Vector3.left, Vector3.up, Vector3.forward);
        Face(Vector3.forward, Vector3.up, Vector3.right);
        Face(Vector3.back, Vector3.right, Vector3.up);
        return Make("FlyerBox", verts, tris);
    }

    static Mesh Torus(float r, float tube, int seg, int sides)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (var i = 0; i <= seg; i++)
        {
            var a = i / (float)seg * Mathf.PI * 2;
            var c = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            for (var j = 0; j <= sides; j++)
            {
                var b = j / (float)sides * Mathf.PI * 2;
                var n = c.normalized * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                verts.Add(c + n * tube);
            }
        }
        for (var i = 0; i < seg; i++)
            for (var j = 0; j < sides; j++)
            {
                var a = i * (sides + 1) + j;
                var b = a + sides + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        return Make("FlyerTorus", verts, tris);
    }

    // Along y from 0 to h.
    static Mesh Cylinder(float r, float h, int seg, bool caps)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (var i = 0; i <= seg; i++)
        {
            var a = i / (float)seg * Mathf.PI * 2;
            verts.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            verts.Add(new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r));
        }
        for (var i = 0; i < seg; i++)
        {
            var a = i * 2;
            tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
            tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
        }
        if (caps)
        {
            for (var end = 0; end < 2; end++)
            {
                var y = end == 0 ? 0 : h;
                var mid = verts.Count;
                verts.Add(new Vector3(0, y, 0));
                for (var i = 0; i <= seg; i++)
                {
                    var a = i / (float)seg * Mathf.PI * 2;
                    verts.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                }
                for (var i = 0; i < seg; i++)
                {
                    if (end == 1) { tris.Add(mid); tris.Add(mid + i + 2); tris.Add(mid + i + 1); }
                    else { tris.Add(mid); tris.Add(mid + i + 1); tris.Add(mid + i + 2); }
                }
            }
        }
        return Make("FlyerCylinder", verts, tris);
    }

    static Mesh Make(string name, List<Vector3> verts, List<int> tris)
    {
        var m = new Mesh { name = name };
        m.SetVertices(verts.ToArray());
        m.SetTriangles(tris.ToArray(), 0);
        m.RecalculateNormals();
        // Box-projected: each point takes the two axes across its own face, so the ends of a can or a tube are
        // textured as well as their sides.
        var n = m.normals;
        var uv = new Vector2[verts.Count];
        for (var i = 0; i < uv.Length; i++)
        {
            var v = verts[i];
            var a = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
            uv[i] = a.y >= a.x && a.y >= a.z ? new Vector2(v.x, v.z) : a.x >= a.z ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y);
        }
        m.SetUVs(0, uv);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    // ---------------------------------------------------------------- building

    // One mesh stretched from a to b, width × thick across (the game's mesh is scaled to fit).
    public static Transform Beam(Transform parent, (Mesh Mesh, Material Mat, int Layer) src, Vector3 a, Vector3 b, float width, float thick, Vector3 up, int item = 0)
    {
        var go = new GameObject("Part") { layer = src.Layer };
        var t = go.transform;
        t.SetParent(parent, false);
        var size = src.Mesh.bounds.size;
        var dir = b - a;
        var rot = Quaternion.LookRotation(dir, Mathf.Abs(Vector3.Dot(dir.normalized, up.normalized)) > 0.99f ? Vector3.right : up);
        var scale = new Vector3(width / Mathf.Max(0.0001f, size.x), thick / Mathf.Max(0.0001f, size.y), dir.magnitude / Mathf.Max(0.0001f, size.z));
        t.localRotation = rot;
        t.localScale = scale;
        t.localPosition = (a + b) / 2 - rot * Vector3.Scale(src.Mesh.bounds.center, scale);
        go.AddComponent<MeshFilter>().sharedMesh = src.Mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = src.Mat;
        if (item > 0) Ingredient(go, item);
        return t;
    }

    // A rope or a tube is a mesh along its y axis.
    public static Transform Line(Transform parent, (Mesh Mesh, Material Mat, int Layer) src, Vector3 a, Vector3 b, float thick, int item = 0)
    {
        var go = new GameObject("Line") { layer = src.Layer };
        var t = go.transform;
        t.SetParent(parent, false);
        var size = src.Mesh.bounds.size;
        var dir = b - a;
        t.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
        t.localScale = new Vector3(thick / Mathf.Max(0.0001f, size.x), dir.magnitude / Mathf.Max(0.0001f, size.y), thick / Mathf.Max(0.0001f, size.z));
        t.localPosition = a - t.localRotation * Vector3.Scale(new Vector3(src.Mesh.bounds.center.x, src.Mesh.bounds.min.y, src.Mesh.bounds.center.z), t.localScale);
        go.AddComponent<MeshFilter>().sharedMesh = src.Mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = src.Mat;
        if (item > 0) Ingredient(go, item);
        return t;
    }

    public static Transform Piece(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Quaternion rot, Vector3 scale, int item = 0)
    {
        var go = new GameObject(name) { layer = Plank.Layer };
        var t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = at;
        t.localRotation = rot;
        t.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (item > 0) Ingredient(go, item);
        return t;
    }

    static void Ingredient(GameObject go, int item)
    {
        var ing = go.AddComponent<StructureCraftingNodeIngredient>();
        ing.OnValidate();
        ing._itemId = item;
        ing._requiresAllPreviousIngredients = true;
    }
}
