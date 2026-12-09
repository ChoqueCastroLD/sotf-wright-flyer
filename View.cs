using TheForest.Utils;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;

namespace WrightFlyer;

// The view from behind the flyer while aboard: it leans into the turns with the wings, swings round with the mouse and
// comes back behind on its own. Toggled with the view key; the player's own eyes are the other choice.
public static class View
{
    public static float Distance = 12.5f, Height = 2.8f, Lean = 0.4f, Fov = 68, FovSpeed = 0.35f, Sens = 0.12f, Lag = 5;
    static Camera _cam, _main;
    static int _mask;
    static bool _on, _locked;
    static Quaternion _rot;
    static Vector2 _orbit;
    static float _lookedAt = -10;
    static Key _key = Key.V;
    static string _keyName;

    public static bool Chasing => _on;

    public static bool KeyPressed()
    {
        var kb = Keyboard.current;
        if (kb == null) return false;
        if (_keyName != Config.ViewKeyName)
        {
            _keyName = Config.ViewKeyName;
            _key = Enum.TryParse<Key>(_keyName, true, out var k) && k != Key.None ? k : Key.V;
        }
        return kb[_key].wasPressedThisFrame;
    }

    public static string KeyLabel => _key.ToString().ToUpperInvariant();

    public static void Boarded(bool pilot)
    {
        if (Config.Chase && !_on) On();
    }

    public static void Left()
    {
        if (_on) Off();
    }

    public static void Toggle()
    {
        if (_on) Off();
        else On();
        Legend.Pulse();
    }

    static Camera Cam()
    {
        if (_cam) return _cam;
        var main = Camera.main;
        if (!main) return null;
        var go = new GameObject("WrightFlyerView");
        Object.DontDestroyOnLoad(go);
        go.SetActive(false);
        _cam = go.AddComponent<Camera>();
        _cam.CopyFrom(main);
        var hd = go.AddComponent<HDAdditionalCameraData>();
        main.GetComponent<HDAdditionalCameraData>()?.CopyTo(hd);
        return _cam;
    }

    static void On()
    {
        var f = Ride.F;
        if (f == null || !Cam()) return;
        _main = Camera.main;
        if (!_main) return;
        _on = true;
        _cam.CopyFrom(_main);
        _cam.depth = _main.depth + 10;
        _cam.nearClipPlane = 0.1f;
        _cam.targetTexture = null;
        _rot = Want(f);
        _orbit = Vector2.zero;
        Place(f, 1);
        _cam.gameObject.SetActive(true);
        _mask = _main.cullingMask;
        _main.cullingMask = 0;
        Lock(true);
    }

    static void Off()
    {
        _on = false;
        if (_cam) _cam.gameObject.SetActive(false);
        if (_main) _main.cullingMask = _mask;
        _main = null;
        Lock(false);
    }

    public static void Reset()
    {
        if (_on) Off();
        if (_cam) Object.Destroy(_cam.gameObject);
        _cam = null;
    }

    // The mouse swings the view, not the player's head.
    static void Lock(bool on)
    {
        if (on == _locked) return;
        _locked = on;
        var fp = LocalPlayer.FpCharacter;
        if (!fp) return;
        try
        {
            if (on) fp.LockView(true, true, false);
            else fp.UnLockView();
        }
        catch (Exception e) { Core.Err(e); }
    }

    static Quaternion Want(Plane f)
    {
        var yaw = f.Yaw + _orbit.x;
        var pitch = Mathf.Clamp(-f.Pitch * 0.35f + 9 + _orbit.y, -30, 70);
        return Quaternion.Euler(pitch, yaw, f.Bank * Lean);
    }

    public static void Late()
    {
        if (!_on) return;
        var f = Ride.F;
        if (f == null || !f.Root || !_cam || !_main) { Off(); return; }
        // (Something else took the picture over, a menu or a cut scene: our view steps aside.)
        if (_main.cullingMask != 0) _mask = _main.cullingMask;
        _main.cullingMask = 0;
        var dt = Time.unscaledDeltaTime;
        if (LocalPlayer.IsInWorld && Mouse.current != null)
        {
            var d = Mouse.current.delta.ReadValue() * Sens;
            if (d.sqrMagnitude > 0.01f) _lookedAt = Time.unscaledTime;
            _orbit.x = Mathf.Repeat(_orbit.x + d.x + 180, 360) - 180;
            _orbit.y = Mathf.Clamp(_orbit.y - d.y, -35, 60);
        }
        // Back behind after a while without the mouse.
        if (Time.unscaledTime - _lookedAt > 1.6f) _orbit = Vector2.Lerp(_orbit, Vector2.zero, 1 - Mathf.Exp(-2.5f * dt));
        Place(f, 1 - Mathf.Exp(-Lag * dt));
    }

    static void Place(Plane f, float k)
    {
        _rot = Quaternion.Slerp(_rot, Want(f), k);
        var pivot = f.Pos + f.Rot * new Vector3(0, 1.6f, 0.2f);
        var dist = Distance + f.Speed * 0.08f;
        var at = pivot - _rot * Vector3.forward * dist + Vector3.up * Height;
        // Never through the ground or a cliff.
        var to = at - pivot;
        if (Physics.SphereCast(pivot, 0.3f, to.normalized, out var hit, to.magnitude, Fx.Solid, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(f.Root) && !Ride.IsPlayer(hit.collider))
            at = pivot + to.normalized * Mathf.Max(1.5f, hit.distance - 0.2f);
        var g = Core.Ground(at) + 0.5f;
        if (at.y < g) at.y = g;
        _cam.transform.position = at;
        _cam.transform.rotation = Quaternion.LookRotation(pivot + _rot * Vector3.forward * 4 - at, _rot * Vector3.up);
        _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, Fov + f.Speed * FovSpeed, 1 - Mathf.Exp(-3 * Time.unscaledDeltaTime));
    }
}
