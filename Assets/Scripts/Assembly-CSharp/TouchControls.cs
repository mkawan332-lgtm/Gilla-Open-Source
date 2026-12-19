// Touch controls for the flat-screen Android build (VR removed).
//
// The desktop build plays with WASD + mouse; this feeds the very same inputs from the
// screen so every existing interaction keeps working unchanged:
//
//   * left thumb      - virtual joystick (move / strafe, push full to run)
//   * drag free area  - look around (feeds the mouse delta + right button, like
//                       holding the right mouse button on PC)
//   * JUMP button     - jump
//   * GRAB button     - hold to grip: pick up the item under the crosshair, monster grab
//   * LIGHT button    - headlamp on/off
//   * tap the world   - a click at the touch point (door buttons, computers, shops...)
//
// Taps are mirrored into a virtual mouse device, because the whole game already
// raycasts through Mouse.current for its non-VR interactions.
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

[DefaultExecutionOrder(-50)] // runs before DesktopTestRig (order 0) reads the state
public class TouchControls : MonoBehaviour
{
    // Read by DesktopTestRig / GillaHeadlamp every frame.
    public static Vector2 Move;     // joystick, clamped to 1; y+ = forward
    public static bool JumpPressed; // true only on the frame JUMP is touched
    public static bool LightHeld;   // true while LIGHT is held down

    private const float TapMove = 14f;      // px before a touch counts as a look drag
    private const float TapSeconds = 0.12f; // held longer than this = click-and-hold

    private enum Role { None, Joy, Look, Grab, Jump, Light, Tap }

    private struct TouchState
    {
        public Role role;
        public Vector2 start;
        public float beganAt;
        public Vector2 last;
        public bool held; // click emitted (finger down on the spot)
        public bool dragged;
    }

    private static TouchControls instance;

    private readonly TouchState[] fingers = new TouchState[10];
    private Vector2 lookDelta;
    private bool looking;
    private int pressFrames;      // frames left to hold a "tap click" down
    private Vector2 pressPos;

    private Mouse mouse;
    private Canvas canvas;
    private RectTransform joyBase;
    private RectTransform joyKnob;
    private RectTransform btnJump;
    private RectTransform btnGrab;
    private RectTransform btnLight;
    private Sprite disc;
    private int lastW;
    private int lastH;

    private Vector2 joyCenter;
    private float joyRadius;
    private float jumpR;
    private float grabR;
    private float lightR;
    private Vector2 jumpCenter;
    private Vector2 grabCenter;
    private Vector2 lightCenter;

    public static TouchControls Ensure()
    {
        if (instance == null)
        {
            GameObject go = new GameObject("TouchControls");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<TouchControls>();
        }
        return instance;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        // Mobile devices (or a touch-capable screen) only: desktop keeps playing
        // with its keyboard and mouse exactly as before.
        if (Application.isMobileDevice || Touchscreen.current != null)
        {
            Ensure();
        }
    }

    private void Awake()
    {
        // The game is built for a wide screen; never show it in portrait.
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;

        disc = MakeDisc(64);
        BuildCanvas();

        // A virtual mouse so the game's existing "click the world" code paths work.
        // (On mobile there is no real mouse, so Mouse.current would be null forever.)
        if (Mouse.current == null)
        {
            try
            {
                mouse = InputSystem.AddDevice<Mouse>("GillaTouchMouse");
                mouse.MakeCurrent();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[TouchControls] virtual mouse unavailable: " + e.Message);
                mouse = null;
            }
        }
    }

    private static Texture2D MakeDisc(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        float r = size * 0.5f - 1f;
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                float a = Mathf.Clamp01(r - d + 1f);
                px[y * size + x] = new Color(1f, 1f, 1f, a * a);
            }
        }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }

    private void BuildCanvas()
    {
        GameObject root = new GameObject("TouchCanvas");
        root.transform.SetParent(transform, false);
        canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000; // above every other overlay the game may draw

        Sprite s = Sprite.Create(disc, new Rect(0f, 0f, disc.width, disc.height), new Vector2(0.5f, 0.5f), 100f);

        joyBase = MakeImage(root.transform, "Joystick", s, new Color(1f, 1f, 1f, 0.16f));
        joyKnob = MakeImage(root.transform, "Knob", s, new Color(1f, 1f, 1f, 0.42f));
        btnJump = MakeImage(root.transform, "Jump", s, new Color(0f, 0f, 0f, 0.38f));
        btnGrab = MakeImage(root.transform, "Grab", s, new Color(0f, 0f, 0f, 0.38f));
        btnLight = MakeImage(root.transform, "Light", s, new Color(0f, 0f, 0f, 0.38f));

        MakeLabel(btnJump, "JUMP");
        MakeLabel(btnGrab, "GRAB");
        MakeLabel(btnLight, "LIGHT");
    }

    private static RectTransform MakeImage(Transform parent, string name, Sprite sprite, Color colour)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = colour;
        img.raycastTarget = false; // we hit-test in code; no EventSystem needed
        RectTransform rt = img.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        return rt;
    }

    private static void MakeLabel(RectTransform button, string text)
    {
        GameObject go = new GameObject("Label");
        go.transform.SetParent(button, false);
        Text label = go.AddComponent<Text>();
        label.text = text;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(1f, 1f, 1f, 0.92f);
        label.raycastTarget = false;
        try
        {
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        catch (System.Exception)
        {
            label.font = null;
        }
        RectTransform rt = label.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private void Layout()
    {
        if (Screen.width == lastW && Screen.height == lastH)
        {
            return;
        }
        lastW = Screen.width;
        lastH = Screen.height;
        float w = lastW;
        float h = lastH;
        float m = h * 0.045f;

        joyRadius = h * 0.13f;
        joyCenter = new Vector2(m + joyRadius + w * 0.02f, h * 0.30f);

        jumpR = h * 0.10f;
        grabR = h * 0.10f;
        lightR = h * 0.062f;

        jumpCenter = new Vector2(w - m - jumpR, m + jumpR);
        grabCenter = new Vector2(w - m - jumpR * 2f - grabR - m * 0.6f, m + grabR);
        lightCenter = new Vector2(w - m - lightR, m + jumpR * 2f + lightR + m * 0.8f);

        Place(joyBase, joyCenter, joyRadius * 2f);
        Place(joyKnob, joyCenter, joyRadius * 0.9f);
        Place(btnJump, jumpCenter, jumpR * 2f);
        Place(btnGrab, grabCenter, grabR * 2f);
        Place(btnLight, lightCenter, lightR * 2f);

        float font = Mathf.Max(12f, h * 0.034f);
        foreach (RectTransform rt in new[] { btnJump, btnGrab })
        {
            Text t = rt.GetComponentInChildren<Text>();
            if (t != null) t.fontSize = Mathf.RoundToInt(font);
        }
        Text lt = btnLight.GetComponentInChildren<Text>();
        if (lt != null) lt.fontSize = Mathf.RoundToInt(font * 0.62f);
    }

    private static void Place(RectTransform rt, Vector2 centre, float size)
    {
        rt.anchoredPosition = centre;
        rt.sizeDelta = new Vector2(size, size);
    }

    private void Update()
    {
        JumpPressed = false;
        LightHeld = false;

        bool playing = GorillaLocomotion.Player.Instance != null && !GillaFreecam.On
                       && Touchscreen.current != null;
        if (canvas != null && canvas.gameObject.activeSelf != playing)
        {
            canvas.gameObject.SetActive(playing);
            if (!playing)
            {
                ClearAll();
            }
        }
        if (!playing)
        {
            QueueMouse(Vector2.zero, false, false, Vector2.zero);
            return;
        }

        Layout();

        Vector2 delta = Vector2.zero;
        bool anyLook = false;

        int count = Input.touchCount;
        for (int i = 0; i < count; i++)
        {
            Touch touch = Input.GetTouch(i);
            int id = touch.fingerId;
            if (id < 0 || id >= fingers.Length) continue;
            Vector2 pos = touch.position;

            switch (touch.phase)
            {
                case TouchPhase.Began:
                    fingers[id] = Begin(pos);
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    Step(id, pos, ref delta, ref anyLook);
                    break;
                case TouchPhase.Ended:
                case TouchPhase.Canceled:
                    End(id, pos);
                    break;
            }
        }

        // Buttons whose state is "held" are recomputed every frame from the roles.
        for (int id = 0; id < fingers.Length; id++)
        {
            if (fingers[id].role == Role.Light)
            {
                LightHeld = true;
            }
        }

        looking = anyLook;
        lookDelta = delta;

        // Build this frame's virtual mouse state.
        bool left = false;
        Vector2 pos2 = LastMousePos();
        for (int id = 0; id < fingers.Length; id++)
        {
            if (fingers[id].role == Role.Grab) { left = true; pos2 = Center(); }
            else if (fingers[id].role == Role.Tap && fingers[id].held) { left = true; pos2 = fingers[id].start; }
        }
        if (pressFrames > 0)
        {
            left = true;
            pos2 = pressPos;
            pressFrames--;
        }
        QueueMouse(pos2, left, looking, delta);
    }

    private TouchState Begin(Vector2 pos)
    {
        TouchState t = new TouchState();
        t.start = pos;
        t.last = pos;
        t.beganAt = Time.unscaledTime;

        if (Inside(pos, jumpCenter, jumpR * 1.15f)) t.role = Role.Jump;
        else if (Inside(pos, grabCenter, grabR * 1.15f)) t.role = Role.Grab;
        else if (Inside(pos, lightCenter, lightR * 1.3f)) t.role = Role.Light;
        else if (Vector2.Distance(pos, joyCenter) <= joyRadius * 1.8f) t.role = Role.Joy;
        else t.role = Role.Tap;

        switch (t.role)
        {
            case Role.Jump:
                JumpPressed = true;
                break;
            case Role.Grab:
                break;
        }
        return t;
    }

    private void Step(int id, Vector2 pos, ref Vector2 delta, ref bool anyLook)
    {
        TouchState t = fingers[id];
        Vector2 moved = pos - t.last;

        switch (t.role)
        {
            case Role.Joy:
                Vector2 v = (pos - joyCenter) / joyRadius;
                Move = Vector2.ClampMagnitude(v, 1f);
                joyKnob.anchoredPosition = joyCenter + Vector2.ClampMagnitude(v, 1f) * joyRadius * 0.6f;
                break;

            case Role.Tap:
                if (!t.held && Vector2.Distance(pos, t.start) > TapMove)
                {
                    // Decided: this is a look drag, not a click.
                    t.role = Role.Look;
                    t.dragged = true;
                    t.last = pos;
                }
                else if (!t.held && !t.dragged && Time.unscaledTime - t.beganAt >= TapSeconds)
                {
                    // Held still long enough: click-and-hold at the touch point.
                    t.held = true;
                }
                break;

            case Role.Look:
                t.dragged = true;
                delta += moved;
                anyLook = true;
                break;
        }

        t.last = pos;
        fingers[id] = t;
    }

    private void End(int id, Vector2 pos)
    {
        TouchState t = fingers[id];
        switch (t.role)
        {
            case Role.Joy:
                Move = Vector2.zero;
                joyKnob.anchoredPosition = joyCenter;
                break;

            case Role.Tap:
                if (!t.held && !t.dragged)
                {
                    // Quick tap: one-frame click at the touch point (world buttons,
                    // computers, shops all raycast through the mouse).
                    pressFrames = 1;
                    pressPos = t.start;
                }
                break;
        }
        fingers[id] = default(TouchState);
        fingers[id].role = Role.None;
    }

    private void ClearAll()
    {
        for (int i = 0; i < fingers.Length; i++)
        {
            fingers[i] = default(TouchState);
        }
        Move = Vector2.zero;
        JumpPressed = false;
        LightHeld = false;
        looking = false;
        lookDelta = Vector2.zero;
        pressFrames = 0;
        if (joyKnob != null) joyKnob.anchoredPosition = joyCenter;
    }

    private Vector2 LastMousePos()
    {
        if (mouse != null && mouse.added)
        {
            return mouse.position.ReadValue();
        }
        return Center();
    }

    private static Vector2 Center()
    {
        return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
    }

    private static bool Inside(Vector2 p, Vector2 centre, float r)
    {
        return Vector2.Distance(p, centre) <= r;
    }

    private void QueueMouse(Vector2 position, bool left, bool right, Vector2 delta)
    {
        if (mouse == null || !mouse.added)
        {
            return;
        }
        MouseState state = new MouseState
        {
            position = position == Vector2.zero ? Center() : position,
            // The look code does "pitch - delta.y", so a raw touch delta would feel
            // upside-down on a phone: flipping Y gives the standard mobile feel
            // (drag up = look up) while PC mice keep behaving exactly as before.
            delta = new Vector2(delta.x, -delta.y)
        };
        state = state.WithButton(MouseButton.Left, left);
        state = state.WithButton(MouseButton.Right, right);
        InputSystem.QueueStateEvent(mouse, state);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }
}
