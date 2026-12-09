using SonsSdk;
using TheForest.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;


namespace WrightFlyer;

// The controls, on screen while they apply: the flyer's icon and name at the top, then one key and what it does per
// line, in the player's language and with the keys they have bound; two thin gauges under the title, the throttle and
// the batteries left. It fades in when a player sits down, pulses when the controls change hands or the view changes,
// and is gone when they leave the seat.
public static class Legend
{
    static GameObject _root;
    static CanvasGroup _group;
    static RectTransform _box, _iconRt;
    static RawImage _icon;
    static TextMeshProUGUI _title;
    static RectTransform _throttle, _charge;
    static readonly List<(GameObject row, TextMeshProUGUI key, TextMeshProUGUI what, RectTransform cap)> _rows = new();
    static float _alpha, _pulse;
    static string _sig;

    
    public static void Clear()
    {
        if (_root) Object.Destroy(_root);
        _root = null;
        _rows.Clear();
        _sig = null;
        _alpha = 0;
    }

    // Something changed (the icon pulses: fully for a new seat or view, a little for the throttle).
    public static void Pulse(bool big = true) => _pulse = Mathf.Max(_pulse, big ? 1 : 0.45f);

    static readonly Dictionary<string, string> _keys = new();
    static float _keysAt = -10;

    // What the player has bound to an action, as the game would write it (short), else the usual key.
    static string Key(InputAction a, string fallback)
    {
        if (a == null) return fallback;
        var id = a.name;
        if (_keys.TryGetValue(id, out var k)) return k;
        try
        {
            var s = InputActionRebindingExtensions.GetBindingDisplayString(a, InputBinding.DisplayStringOptions.DontIncludeInteractions, "MouseandKeyboardScheme");
            if (string.IsNullOrWhiteSpace(s)) s = InputActionRebindingExtensions.GetBindingDisplayString(a, InputBinding.DisplayStringOptions.DontIncludeInteractions, null);
            // (Bound on keyboard and pad alike: the keyboard's.)
            if (s != null && s.Contains('|')) s = s.Split('|')[0].Trim();
            k = string.IsNullOrWhiteSpace(s) || s.Length > (s.Contains('/') ? 14 : 9) ? fallback : s.Replace("Left Button", "LMB").Replace("Right Button", "RMB").Replace("Space", "Space");
        }
        catch { k = fallback; }
        _keys[id] = k;
        return k;
    }

    // Two directions of one axis (W/S, A/D): the game binds them as a composite.
    static string Axis(InputAction a, string fallback)
    {
        var k = Key(a, fallback);
        return k.Replace(" / ", "/").Replace("|", "/");
    }

    // The game writes an axis low end first (S/W): for going forward and back, the forward key first.
    static string Ahead(string k)
    {
        var parts = k.Split('/');
        return parts.Length == 2 ? parts[1] + "/" + parts[0] : k;
    }

    static Image Box(string name, Transform parent, Color c)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    static TMP_FontAsset _font;
    static TMP_FontAsset Font => _font ??= GameResources.GetFont("RobotoCondensed-Regular SDF") ?? GameResources.GetFont("Roboto-Regular SDF") ?? TMP_Settings.defaultFontAsset;

    static TextMeshProUGUI Text(string name, Transform parent, float size, TextAlignmentOptions align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.font = Font;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        return t;
    }

    const float Width = 350, RowH = 30, Top = 52;

    static void Build()
    {
        _root = new GameObject("WrightFlyerLegend");
        Object.DontDestroyOnLoad(_root);
        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1;
        _group = _root.AddComponent<CanvasGroup>();
        _group.alpha = 0;
        _group.interactable = false;
        _group.blocksRaycasts = false;
        // Bottom right, above the game's minimap and status rings.
        _box = Box("Legend", _root.transform, new Color(0, 0, 0, 0.42f)).rectTransform;
        _box.anchorMin = _box.anchorMax = new Vector2(1, 0);
        _box.pivot = new Vector2(1, 0);
        _box.anchoredPosition = new Vector2(-48, 330);
        var line = Box("Line", _box, new Color(1, 1, 1, 0.35f)).rectTransform;
        line.anchorMin = new Vector2(0, 1);
        line.anchorMax = new Vector2(1, 1);
        line.pivot = new Vector2(0.5f, 1);
        line.sizeDelta = new Vector2(-24, 1.5f);
        line.anchoredPosition = new Vector2(0, -Top + 4);
        var ig = new GameObject("Mode");
        ig.transform.SetParent(_box, false);
        _icon = ig.AddComponent<RawImage>();
        _icon.raycastTarget = false;
        _iconRt = _icon.rectTransform;
        _iconRt.anchorMin = _iconRt.anchorMax = new Vector2(0, 1);
        _iconRt.pivot = new Vector2(0.5f, 0.5f);
        _iconRt.anchoredPosition = new Vector2(34, -Top / 2);
        _iconRt.sizeDelta = new Vector2(40, 40);
        _title = Text("Title", _box, 25, TextAlignmentOptions.MidlineLeft);
        var tr = _title.rectTransform;
        tr.anchorMin = new Vector2(0, 1);
        tr.anchorMax = new Vector2(1, 1);
        tr.pivot = new Vector2(0, 0.5f);
        tr.anchoredPosition = new Vector2(64, -Top / 2);
        tr.sizeDelta = new Vector2(-76 - 112, Top);
        _title.enableAutoSizing = true;
        _title.fontSizeMin = 16;
        _title.fontSizeMax = 25;
        _throttle = Gauge(-Top + 13, new Color(1, 0.78f, 0.35f, 0.95f));
        _charge = Gauge(-Top + 8, new Color(0.45f, 0.9f, 0.55f, 0.95f));
    }

    // A thin bar right of the title, filled from the left.
    static RectTransform Gauge(float y, Color c)
    {
        var back = Box("Gauge", _box, new Color(1, 1, 1, 0.14f)).rectTransform;
        back.anchorMin = back.anchorMax = new Vector2(1, 1);
        back.pivot = new Vector2(1, 0.5f);
        back.sizeDelta = new Vector2(90, 3);
        back.anchoredPosition = new Vector2(-14, y);
        var fill = Box("Fill", back, c).rectTransform;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0, 1);
        fill.pivot = new Vector2(0, 0.5f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        return fill;
    }

    static void Rows(List<(string key, string what)> lines)
    {
        while (_rows.Count < lines.Count)
        {
            var row = new GameObject("Row");
            row.transform.SetParent(_box, false);
            var rt = row.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(0, RowH);
            // A key cap: a light outline round the key's name.
            var cap = Box("Cap", rt, new Color(1, 1, 1, 0.9f)).rectTransform;
            cap.anchorMin = cap.anchorMax = new Vector2(0, 0.5f);
            cap.pivot = new Vector2(0, 0.5f);
            cap.anchoredPosition = new Vector2(14, 0);
            var inner = Box("Inner", cap, new Color(0.08f, 0.08f, 0.08f, 0.92f)).rectTransform;
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = new Vector2(1.5f, 1.5f);
            inner.offsetMax = new Vector2(-1.5f, -1.5f);
            var key = Text("Key", cap, 16, TextAlignmentOptions.Center);
            key.fontStyle = FontStyles.Bold;
            var kr = key.rectTransform;
            kr.anchorMin = Vector2.zero;
            kr.anchorMax = Vector2.one;
            kr.offsetMin = kr.offsetMax = Vector2.zero;
            var what = Text("What", rt, 19, TextAlignmentOptions.MidlineLeft);
            what.color = new Color(1, 1, 1, 0.92f);
            var wr = what.rectTransform;
            wr.anchorMin = new Vector2(0, 0);
            wr.anchorMax = new Vector2(1, 1);
            wr.offsetMin = new Vector2(112, 0);
            wr.offsetMax = new Vector2(-10, 0);
            _rows.Add((row, key, what, cap));
        }
        var widest = Width;
        for (var i = 0; i < _rows.Count; i++)
        {
            var r = _rows[i];
            var on = i < lines.Count;
            r.row.SetActive(on);
            if (!on) continue;
            r.key.text = lines[i].key;
            r.what.text = lines[i].what;
            r.cap.sizeDelta = new Vector2(Mathf.Clamp(r.key.preferredWidth + 16, 34, 90), 24);
            r.row.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -Top - 6 - i * RowH);
            widest = Mathf.Max(widest, 112 + r.what.preferredWidth + 18);
        }
        _box.sizeDelta = new Vector2(Mathf.Min(widest, 460), Top + 14 + lines.Count * RowH);
    }

    public static void Tick()
    {
        var f = Ride.F;
        var pilot = Ride.Pilot;
        var want = f != null && LocalPlayer.IsInWorld && Config.Legend && Sons.Gui.UiManager.IsHudActive;
        if (!want && _alpha <= 0) { if (_root && _root.activeSelf) _root.SetActive(false); return; }
        if (!_root) Build();
        if (!_root.activeSelf) _root.SetActive(true);
        var dt = Time.unscaledDeltaTime;
        _alpha = Mathf.MoveTowards(_alpha, want ? 1 : 0, dt * (want ? 4 : 3));
        _group.alpha = _alpha;
        if (!want) return;
        if (Time.unscaledTime - _keysAt > 5) { _keysAt = Time.unscaledTime; _keys.Clear(); _sig = null; }
        var map = Sons.Input.InputSystem.InputMapping.@default;
        var lines = new List<(string, string)>();
        if (pilot)
        {
            lines.Add((Key(map.Run, "Shift") + "/" + Key(map.Crouch, "C"), Lang.T(Lang.Throttle)));
            lines.Add((Config.Invert ? Axis(map.Vertical, "S/W") : Ahead(Axis(map.Vertical, "S/W")), Lang.T(Lang.Pitch)));
            lines.Add((Axis(map.Horizontal, "A/D"), Lang.T(Lang.Bank)));
        }
        // (Riding along with nobody at the controls: the other seat is theirs to take, even in the air.)
        else if (f.Spots[0] == 0) lines.Add((Key(map.Take, "E"), Lang.T(Lang.TakeControls)));
        lines.Add((View.KeyLabel, Lang.T(Lang.View)));
        lines.Add((Key(map.Jump, "Space"), Lang.T(Lang.JumpOut)));
        var sig = (pilot ? "p" : "r") + (View.Chasing ? "c" : "e") + string.Join("|", lines);
        if (sig != _sig)
        {
            if (_sig != null && _sig.Substring(0, 2) != sig.Substring(0, 2)) Pulse();
            _sig = sig;
            _icon.texture = Assets.Tex("flyer");
            _icon.enabled = _icon.texture;
            _title.text = Lang.T(Lang.Title);
            Rows(lines);
        }
        Fill(_throttle, f.Throttle);
        Fill(_charge, f.Cap > 0 ? f.Charge / f.Cap : 0);
        _pulse = Mathf.MoveTowards(_pulse, 0, dt * 2.5f);
        var s = 1 + Mathf.Sin(_pulse * Mathf.PI) * 0.35f;
        _iconRt.localScale = new Vector3(s, s, 1);
    }

    static void Fill(RectTransform r, float k)
    {
        if (!r) return;
        k = Mathf.Clamp01(k);
        if (Mathf.Abs(r.anchorMax.x - k) > 0.002f) r.anchorMax = new Vector2(k, 1);
    }
}
