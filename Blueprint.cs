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
            // The game places a structure where the player looks, minus its own radius. The flyer is wide, so with the
            // usual reach (1.2) the kit stuck to the player's feet; 4 lets it follow the aim out to about 11 m.
            recipe._maxDistanceMultiplier = 4;
            // Only what the wings would really hit counts against the spot: trees, props, blockers. Not the ground
            // itself (terrain and the rock that works as ground), so a slope is fine, nor grass, water or the player.
            recipe._useOverrideOverlapsLayerMask = true;
            recipe._overrideOverlapsLayerMask = LayerMask.GetMask("TreeWS", "Prop", "Blocker", "SmallDynamic");
            Pin(recipe._builtPrefab);
            if (!Core.Ds) Page(recipe);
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

    // Knee height: a sloping beach under the wide wings is fine, a rock or a tree is not.
    public static float BoxFloor = 0.8f;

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
