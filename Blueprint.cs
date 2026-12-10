using Bolt;
using Endnight.Rendering;
using System.Reflection;
using HarmonyLib;
using Sons.Crafting.Structures;
using SonsSdk;
using SonsSdk.Building;
using TheForest.Utils;

namespace WrightFlyer;

// The flyer in the blueprint book: placed like any structure, its wings, frame, motor and propellers filled in with
// sticks, cloth, rope, planks, wire, a circuit board and tech mesh. Finishing it does not leave a structure behind: it
// becomes a flyer, standing on its skids, waiting for batteries.
public static class Blueprint
{
    public const int RecipeId = 7500600;
    const string Prefix = "WrightFlyerKit", PageTitle = "BLUEPRINT_PAGE_WRIGHT_FLYER";
    static ScrewStructureRegistration _reg;
    static Texture2D _page;
    static readonly List<Il2CppSystem.Object> Kept = new();

    static StructureRecipe Recipe() => CustomBlueprintManager.GetProcessedRecipes().FirstOrDefault(r => r._id == RecipeId);

    static bool Ours(StructureCraftingNode n) => n && n._recipe && n._recipe._id == RecipeId;

    public static void Register()
    {
        try
        {
            if (!StructureCraftingSystem.TryGetInstance(out _)) return;
            AccessTools.Method(typeof(CustomBlueprintManager), "InitializePrefabs")?.Invoke(null, null);
            if (_reg == null)
            {
                if (!Parts.Find()) return;
                var ghost = Model.Ghost(Prefix);
                Core.Log("kit: " + string.Join(", ", Model.Count(ghost).Select(kv => $"{kv.Key}x{kv.Value}")));
                _reg = new ScrewStructureRegistration(ghost, RecipeId, "WrightFlyerRecipe");
                CustomBlueprintManager.OnCraftingNodeCreated.Subscribe(OnNode);
                _page = Assets.Tex("FlyerPage");
            }
            CustomBlueprintManager.SetupObjectAsCraftingNode(_reg);
            var recipe = Recipe();
            if (!recipe) return;
            recipe._alignToSurface = false;
            // Only what a flyer can really hit counts against the spot: trees, rocks, props, blockers, the ground.
            // (Not the grass and sticks, the water, or the player's own hands and feet.)
            recipe._useOverrideOverlapsLayerMask = true;
            recipe._overrideOverlapsLayerMask = LayerMask.GetMask("TreeWS", "Prop", "BasicCollider", "Blocker", "Terrain", "SmallDynamic");
            Pin(recipe._builtPrefab);
            Page(recipe);
        }
        catch (Exception e) { Core.Err(e); }
    }

    static void Page(StructureRecipe recipe)
    {
        var title = Lang.T(Lang.Title);
        LocalizationTools.ItemsTable.AddEntry(PageTitle, title);
        if (!string.IsNullOrEmpty(recipe._localizationId)) LocalizationTools.ItemsTable.AddEntry(recipe._localizationId, title);
        if (!_page) return;
        var pages = ItemTools.GetHeldPrefab(ItemTools.Identifiers.BlueprintBook).GetComponent<Sons.Weapon.BlueprintBookController>()._pages._pages;
        for (var i = 0; i < pages.Count; i++)
            if (pages[i]._topRecipe == recipe) return;
        CustomBlueprintManager.CreateBookPage(recipe, null, _page);
        pages[pages.Count - 1]._pageTitleLocalizationId = PageTitle;
    }

    static void Pin(GameObject go)
    {
        if (go && go.GetComponent<UnityUtils.PrefabComponentEnabler>() is { } e && e.ComponentsToEnable.Get() is { } list) Kept.Add(list);
    }

    static void OnNode(StructureCraftingNode node)
    {
        if (!Ours(node)) return;
        Pin(node.gameObject);
        var root = node.transform;
        var bounds = new Bounds(root.position, Vector3.zero);
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            bounds.Encapsulate(r.bounds);
            r.gameObject.AddComponent<StructureGhostSwapper>().Enable(false);
        }
        if (node.GetComponent<BoxCollider>() is { } box)
        {
            // From knee height up: a sloping beach under the wide wings is fine, a rock or a tree is not.
            var lo = root.position.y + BoxFloor;
            var top = Mathf.Max(bounds.max.y, lo + 1);
            box.center = new Vector3(bounds.center.x, (lo + top) / 2, bounds.center.z) - root.position;
            box.size = new Vector3(bounds.size.x, top - lo, bounds.size.z);
            if (root.Find("StructureInteractionObjects/UiLocator") is { } locator) locator.localPosition = new Vector3(0, 1.8f, 0.8f);
        }
    }

    // The kit is wide and deep: it goes down a good few steps ahead of the player (never around them), lifted a
    // little off the ground so a sloping beach doesn't cut into it. The finished flyer settles onto its skids.
    public static float Reach = 7, Lift = 0.4f, BoxFloor = 0.3f;

    [HarmonyPatch]
    static class Ahead
    {
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("TheForest.Player.Actions.PlayerStructurePlaceAction+SinglePlaceOperation"), "CheckIfPlacementSpaceIsValid");

        static void Prefix(object[] __args)
        {
            try
            {
                if (__args == null || __args.Length == 0 || __args[0] is not StructureCraftingNode node || !Ours(node) || !LocalPlayer.Transform) return;
                var cam = LocalPlayer.MainCamTr;
                var fwd = cam ? cam.forward : LocalPlayer.Transform.forward;
                fwd.y = 0;
                if (fwd.sqrMagnitude < 0.01f) return;
                fwd.Normalize();
                var me = LocalPlayer.Transform.position;
                var at = node.transform.position;
                var flat = at - me;
                flat.y = 0;
                var p = float.IsNaN(at.x) || flat.magnitude < Reach ? me + fwd * Reach : at;
                p.y = Core.Ground(p) + Lift;
                node.transform.position = p;
            }
            catch (Exception e) { Core.Err(e); }
        }
    }

    // The last piece added: the host turns the kit into a flyer. (A client that finishes it tells the host.)
    [HarmonyPatch(typeof(StructureCraftingNode), nameof(StructureCraftingNode.StructureCompleted))]
    static class OnCompleted
    {
        static bool Prefix(StructureCraftingNode __instance)
        {
            if (!Ours(__instance)) return true;
            var t = __instance.transform;
            var pos = t.position;
            var yaw = t.eulerAngles.y;
            Core.Safe(() =>
            {
                if (Core.Client) Net.Built(pos, yaw);
                else Finish(pos, yaw, __instance);
            });
            return false;
        }
    }

    // On the host: the flyer, once, and the kit gone.
    public static void Finish(Vector3 pos, float yaw, StructureCraftingNode node = null)
    {
        if (!node)
            foreach (var n in Object.FindObjectsOfType<StructureCraftingNode>())
                if (Ours(n) && (n.transform.position - pos).sqrMagnitude < 1) { node = n; break; }
        if (!Fleet.All.Any(b => (b.Pos - pos).sqrMagnitude < 4)) Fleet.Built(pos, yaw);
        if (!node) return;
        var e = node.GetComponent<BoltEntity>();
        if (e && e.isAttached && Core.Online) BoltNetwork.Destroy(node.gameObject);
        else Object.Destroy(node.gameObject);
    }

    [HarmonyPatch(typeof(ScrewStructureManager), "Sons_Save_ISaveGameSerializer_Sons_Crafting_Structures_ScrewStructureManager_ScrewStructuresData__OnDeserialize")]
    static class OnLoadStructures
    {
        static void Prefix() => Register();
    }

    [HarmonyPatch(typeof(PrefabDatabase), nameof(PrefabDatabase.Find))]
    static class OnFind
    {
        static void Prefix(PrefabId id)
        {
            if (_reg == null && id.Value is RecipeId or RecipeId - 1) Register();
        }
    }
}

// Pictures shipped inside the dll.
public static class Assets
{
    static readonly Dictionary<string, Texture2D> _tex = new();

    public static Texture2D Tex(string name)
    {
        if (_tex.TryGetValue(name, out var t) && t) return t;
        try
        {
            using var s = typeof(Assets).Assembly.GetManifestResourceStream($"WrightFlyer.Assets.{name}.png");
            if (s == null) return null;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "WrightFlyer" + name, wrapMode = TextureWrapMode.Clamp };
            if (!ImageConversion.LoadImage(t, ms.ToArray(), false)) return null;
            t.hideFlags = HideFlags.HideAndDontSave;
            _tex[name] = t;
            return t;
        }
        catch (Exception e) { Core.Err(e); return null; }
    }
}
