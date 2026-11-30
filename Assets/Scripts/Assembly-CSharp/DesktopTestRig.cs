// Desktop and touch controls for playing without a headset.
// The original build had a small editor-only rig here (WASD slid the player around at a fixed
// height). This Redux version replaces it with Roblox-style keyboard and mouse movement, and
// the Android flatscreen port adds the same scheme as touch controls: a floating joystick on
// the left of the screen to walk, drag on the right to look, a quick tap to grip, and buttons
// to jump, run, reach and grip.
// It only runs on PC or Android/iOS, and only when no headset is active; on the Quest it
// switches itself off and the VR arm-swing locomotion is untouched.
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;

public class DesktopTestRig : MonoBehaviour
{
    public Transform head;
    public Transform leftHand;
    public Transform rightHand;
    public float moveSpeed = 2.5f;     // kept for the scene's saved value; see walkSpeed
    public float lookSpeed = 2.2f;
    [Header("Android touch controls")]
    [Tooltip("Camera degrees per pixel of drag.")]
    public float touchLookSpeed = 0.12f;
    [Tooltip("Joystick deadzone, 0..1.")]
    public float joystickDeadzone = 0.08f;

    // Roblox defaults: WalkSpeed 16 studs/s and JumpHeight 7.2 studs, at roughly 0.28 m per stud.
    private const float WalkSpeed = 4.5f;
    private const float RunSpeed = 7.5f;
    private const float JumpHeight = 2.0f;
    private const float Acceleration = 60f;      // snappy: full speed in under 0.1 s
    private const float AirControl = 0.6f;
    private const float EyeHeight = 1.5f;

    private float yaw;
    private float pitch;
    private bool active;
    private bool mobile;
    private bool shiftLock;
    private Rigidbody body;
    private GorillaLocomotion.Player vrMove;
    private Vector3 wish;
    private bool jumpQueued;
    private bool grounded;
    private static readonly Quaternion GripFromAim = Quaternion.Euler(-60f, 0f, 0f);

    // Touch state.
    private int moveFinger = -1;
    private int lookFinger = -1;
    private Vector2 moveOrigin;
    private Vector2 moveKnob;
    private Vector2 lookLast;
    private float lookTravel;
    private float lookStart;
    private bool runToggle;
    private bool reachToggle;
    private bool gripHeld;
    private float gripPulseUntil;
    private int[] btnFinger = new int[4] { -1, -1, -1, -1 };
    private Texture2D ringTex;
    private Texture2D discTex;
    private Texture2D discTexOn;
    private GUIStyle labelStyle;

    private static bool OnPc
    {
        get
        {
            if (Application.isEditor) return true;
            RuntimePlatform p = Application.platform;
            return p == RuntimePlatform.WindowsPlayer || p == RuntimePlatform.LinuxPlayer || p == RuntimePlatform.OSXPlayer;
        }
    }

    private static bool OnTouch
    {
        get
        {
            return Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
        }
    }

    private void Start()
    {
        if (!OnPc && !OnTouch)
        {
            enabled = false;
            return;
        }
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (device.isValid)
        {
            enabled = false;   // a headset is in use: leave VR movement alone
            return;
        }
        active = true;
        mobile = OnTouch;
        body = GetComponent<Rigidbody>();
        vrMove = GetComponent<GorillaLocomotion.Player>();
        if (vrMove != null)
        {
            vrMove.enabled = false;   // arm-swing locomotion would fight the keyboard
        }
        if (head != null)
        {
            head.localPosition = new Vector3(0f, EyeHeight, 0f);
            yaw = head.eulerAngles.y;
        }
        if (body != null)
        {
            body.isKinematic = false;
            body.useGravity = true;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }
        if (mobile)
        {
            // Fail-safe: on a phone the XR system can half-initialize and keep holding the
            // display even with no headset (black screen, then the app exits). Turn XR off
            // entirely so the normal camera renders — this rig only runs when there is no
            // headset, so nothing VR is lost.
            XRSettings.enabled = false;
            Application.targetFrameRate = 72;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Debug.Log("[DesktopTestRig] no headset detected - touch controls on (left: joystick to walk, right: drag to look, quick tap: grip; buttons: jump, run, hands, grip).");
        }
        else
        {
            Debug.Log("[DesktopTestRig] no headset detected - desktop controls on (WASD move, Space jump, Shift run, right mouse or arrow keys look, Left Ctrl mouse lock, Q/E reach).");
        }
    }

    private static bool Key(Key key, KeyCode legacy)
    {
        Keyboard k = Keyboard.current;
        if (k != null) return k[key].isPressed;
        return Input.GetKey(legacy);
    }

    private static bool KeyDown(Key key, KeyCode legacy)
    {
        Keyboard k = Keyboard.current;
        if (k != null) return k[key].wasPressedThisFrame;
        return Input.GetKeyDown(legacy);
    }

    private bool wasHeld;

    private static bool Held
    {
        get
        {
            KillCam cam = KillCam.Local;
            return cam != null && cam.Busy;
        }
    }

    private void Update()
    {
        if (!active || head == null) return;
        if (GillaFreecam.On) { wish = Vector3.zero; return; }
        // While the game has hold of you (grabbed, being killed, dead, respawning) the kill
        // camera owns the head, hands and body: keyboard, mouse and touch stand down until it lets go.
        if (Held) { wish = Vector3.zero; jumpQueued = false; TouchReset(); return; }

        bool gl = false;
        bool gr = false;
        float v = 0f;
        float h = 0f;
        bool run = false;
        float leftReach = 0.45f;
        float rightReach = 0.45f;

        // Android touch first: it feeds the very same channels the keyboard and mouse use.
        if (mobile)
        {
            TouchInput(ref gl, ref gr, ref h, ref v, ref run, ref leftReach, ref rightReach);
        }

        // Left Ctrl: mouse lock, like Roblox's shift lock (the mouse turns the camera freely).
        if (KeyDown(UnityEngine.InputSystem.Key.LeftCtrl, KeyCode.LeftControl))
        {
            shiftLock = !shiftLock;
            Cursor.lockState = shiftLock ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !shiftLock;
        }

        // Look: hold right mouse (or mouse lock), or the left/right arrow keys.
        Mouse mouse = Mouse.current;
        Vector2 delta = Vector2.zero;
        bool looking = shiftLock;
        if (mouse != null)
        {
            looking = looking || mouse.rightButton.isPressed;
            delta = mouse.delta.ReadValue();
        }
        else
        {
            looking = looking || Input.GetMouseButton(1);
            delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        }
        if (looking)
        {
            yaw += delta.x * 0.1f * lookSpeed;
            pitch = Mathf.Clamp(pitch - delta.y * 0.1f * lookSpeed, -85f, 85f);
        }
        float turn = (Key(UnityEngine.InputSystem.Key.RightArrow, KeyCode.RightArrow) ? 1f : 0f) - (Key(UnityEngine.InputSystem.Key.LeftArrow, KeyCode.LeftArrow) ? 1f : 0f);
        yaw += turn * 120f * Time.deltaTime;

        // Move: WASD relative to where the camera faces, flat on the ground.
        v += (Key(UnityEngine.InputSystem.Key.W, KeyCode.W) || Key(UnityEngine.InputSystem.Key.UpArrow, KeyCode.UpArrow) ? 1f : 0f)
           - (Key(UnityEngine.InputSystem.Key.S, KeyCode.S) || Key(UnityEngine.InputSystem.Key.DownArrow, KeyCode.DownArrow) ? 1f : 0f);
        h += (Key(UnityEngine.InputSystem.Key.D, KeyCode.D) ? 1f : 0f)
           - (Key(UnityEngine.InputSystem.Key.A, KeyCode.A) ? 1f : 0f);
        // Grips: Z closes the left hand, C the right, left mouse button both. They pick up items
        // and body parts, and are a monster's grab. WASD is also the left stick, which is how a
        // walking monster moves; the touch joystick feeds the same channel.
        bool click = mouse != null ? mouse.leftButton.isPressed : Input.GetMouseButton(0);
        gl = gl || click || Key(UnityEngine.InputSystem.Key.Z, KeyCode.Z);
        gr = gr || click || Key(UnityEngine.InputSystem.Key.C, KeyCode.C);
        run = run || Key(UnityEngine.InputSystem.Key.LeftShift, KeyCode.LeftShift);
        if (Key(UnityEngine.InputSystem.Key.Q, KeyCode.Q)) leftReach = 0.75f;
        if (Key(UnityEngine.InputSystem.Key.E, KeyCode.E)) rightReach = 0.75f;
        if (reachToggle)
        {
            leftReach = 0.75f;
            rightReach = 0.75f;
        }
        MonsterPlayer.TestGrips = (gl ? 1 : 0) | (gr ? 2 : 0);
        GillaSticks.DeskOn = true;
        GillaSticks.DeskLeft = Vector2.ClampMagnitude(new Vector2(h, v), 1f);

        head.rotation = Quaternion.Euler(pitch, yaw, 0f);

        Quaternion flat = Quaternion.Euler(0f, yaw, 0f);
        Vector3 dir = Vector3.ClampMagnitude(flat * new Vector3(h, 0f, v), 1f);
        wish = dir * (run ? RunSpeed : WalkSpeed);
        if (KeyDown(UnityEngine.InputSystem.Key.Space, KeyCode.Space)) jumpQueued = true;

        if (body == null)
        {
            // no physics body to push: slide the transform (the original rig's behaviour)
            transform.position += wish * Time.deltaTime;
        }

        // Hands float in front of the camera; Q and E (or the MAOS button) reach them forward.
        if (leftHand != null)
        {
            leftHand.position = head.position + head.rotation * new Vector3(-0.25f, -0.35f, leftReach);
            leftHand.rotation = head.rotation * GripFromAim;
        }
        if (rightHand != null)
        {
            rightHand.position = head.position + head.rotation * new Vector3(0.25f, -0.35f, rightReach);
            rightHand.rotation = head.rotation * GripFromAim;
        }
    }

    private void FixedUpdate()
    {
        if (!active || body == null) return;
        if (Held)
        {
            wasHeld = true;
            return;
        }
        if (wasHeld)
        {
            // just released or respawned: take the body back from the kill camera
            wasHeld = false;
            body.isKinematic = false;
            body.useGravity = true;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            if (head != null) yaw = head.eulerAngles.y;
            pitch = 0f;
        }
        if (body.isKinematic) return;
        if (vrMove != null && vrMove.enabled) vrMove.enabled = false;
        // The VR script normally keeps the body capsule under the head; do it here instead so
        // the player stands on the ground with feet at the rig's origin.
        if (vrMove != null && vrMove.bodyCollider != null)
        {
            CapsuleCollider capsule = vrMove.bodyCollider;
            capsule.enabled = true;
            capsule.isTrigger = false;
            capsule.direction = 1;
            capsule.center = Vector3.zero;
            capsule.height = 1.5f / Mathf.Max(capsule.transform.lossyScale.y, 0.01f);
            capsule.transform.rotation = Quaternion.identity;
            capsule.transform.position = transform.position + Vector3.up * 0.75f;
        }

        // Grounded when something solid is just under the feet.
        Vector3 origin = transform.position + Vector3.up * 0.6f;
        RaycastHit hit;
        grounded = Physics.SphereCast(origin, 0.2f, Vector3.down, out hit, 0.75f, ~0, QueryTriggerInteraction.Ignore)
                   && !hit.collider.transform.IsChildOf(transform);

        Vector3 vel = body.linearVelocity;
        Vector3 flatVel = new Vector3(vel.x, 0f, vel.z);
        float rate = Acceleration * (grounded ? 1f : AirControl);
        flatVel = Vector3.MoveTowards(flatVel, wish, rate * Time.fixedDeltaTime);
        vel.x = flatVel.x;
        vel.z = flatVel.z;
        if (jumpQueued && grounded)
        {
            vel.y = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * JumpHeight);
        }
        jumpQueued = false;
        body.linearVelocity = vel;
    }

    private void OnDisable()
    {
        if (shiftLock)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    // ------------------------------------------------------------------ touch

    private Vector2 ToGui(Vector2 touchPos)
    {
        // Touches are reported with a bottom-left origin; OnGUI wants top-left.
        return new Vector2(touchPos.x, Screen.height - touchPos.y);
    }

    private float UiScale
    {
        get { return Mathf.Clamp(Screen.height / 1080f, 0.75f, 3f); }
    }

    private Vector2 BtnCenter(int i)
    {
        float s = UiScale;
        float w = Screen.width;
        float ht = Screen.height;
        if (i == 0) return new Vector2(w - 150f * s, ht - 150f * s);   // PULAR (jump)
        if (i == 1) return new Vector2(w - 150f * s, ht - 400f * s);   // AGARRAR (grip)
        if (i == 2) return new Vector2(w - 400f * s, ht - 150f * s);   // CORRER (run)
        return new Vector2(w - 400f * s, ht - 400f * s);               // MAOS (reach)
    }

    private float BtnRadius(int i)
    {
        return (i < 2 ? 115f : 80f) * UiScale;
    }

    private int BtnAt(Vector2 gui)
    {
        for (int i = 0; i < 4; i++)
        {
            if (Vector2.Distance(gui, BtnCenter(i)) <= BtnRadius(i)) return i;
        }
        return -1;
    }

    private void TouchInput(ref bool gl, ref bool gr, ref float h, ref float v, ref bool run, ref float leftReach, ref float rightReach)
    {
        gripHeld = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            int id = t.fingerId;
            Vector2 gui = ToGui(t.position);
            if (id == moveFinger)
            {
                moveKnob = gui;
                if (t.phase == UnityEngine.TouchPhase.Ended || t.phase == UnityEngine.TouchPhase.Canceled) TouchRelease();
                continue;
            }
            if (id == lookFinger)
            {
                if (t.phase == UnityEngine.TouchPhase.Ended || t.phase == UnityEngine.TouchPhase.Canceled)
                {
                    // A quick, still tap grips both hands for a moment (picks items up).
                    if (Time.unscaledTime - lookStart < 0.3f && lookTravel < 20f * UiScale)
                    {
                        gripPulseUntil = Time.time + 0.45f;
                    }
                    lookFinger = -1;
                    continue;
                }
                Vector2 step = t.position - lookLast;
                lookLast = t.position;
                lookTravel += step.magnitude;
                yaw += step.x * touchLookSpeed;
                pitch = Mathf.Clamp(pitch + step.y * touchLookSpeed, -85f, 85f);
                continue;
            }
            bool tracked = false;
            for (int b = 0; b < 4 && !tracked; b++)
            {
                if (btnFinger[b] == id)
                {
                    if (t.phase == UnityEngine.TouchPhase.Ended || t.phase == UnityEngine.TouchPhase.Canceled) btnFinger[b] = -1;
                    tracked = true;
                }
            }
            if (tracked) continue;
            if (t.phase != UnityEngine.TouchPhase.Began) continue;
            int btn = BtnAt(gui);
            if (btn == 0)
            {
                jumpQueued = true;
                btnFinger[0] = id;
            }
            else if (btn == 1)
            {
                btnFinger[1] = id;   // grip while held
            }
            else if (btn == 2)
            {
                runToggle = !runToggle;
            }
            else if (btn == 3)
            {
                reachToggle = !reachToggle;
            }
            else if (gui.x < Screen.width * 0.42f && moveFinger == -1)
            {
                moveFinger = id;
                moveOrigin = gui;
                moveKnob = gui;
            }
            else if (lookFinger == -1)
            {
                lookFinger = id;
                lookLast = t.position;
                lookTravel = 0f;
                lookStart = Time.unscaledTime;
            }
        }
        if (btnFinger[1] != -1) gripHeld = true;
        if (moveFinger != -1)
        {
            Vector2 d = moveKnob - moveOrigin;
            float radius = 130f * UiScale;
            d /= radius;
            if (d.sqrMagnitude > 1f) d = d.normalized;
            if (d.magnitude < joystickDeadzone) d = Vector2.zero;
            h += d.x;
            v += -d.y;   // GUI y grows downward: dragging up is forward
        }
        bool pulse = Time.time < gripPulseUntil;
        if (gripHeld || pulse)
        {
            gl = true;
            gr = true;
        }
        run = run || runToggle;
        if (reachToggle)
        {
            leftReach = 0.75f;
            rightReach = 0.75f;
        }
    }

    private void TouchRelease()
    {
        moveFinger = -1;
        moveKnob = moveOrigin;
    }

    private void TouchReset()
    {
        TouchRelease();
        lookFinger = -1;
        btnFinger[0] = -1;
        btnFinger[1] = -1;
    }

    // ------------------------------------------------------------------ touch UI

    private void OnGUI()
    {
        if (!active || !mobile) return;
        EnsureUi();
        float s = UiScale;
        if (moveFinger != -1)
        {
            DrawCircle(moveOrigin, 130f * s, ringTex);
            DrawCircle(moveKnob, 55f * s, discTex);
        }
        else
        {
            DrawCircle(new Vector2(Screen.width * 0.18f, Screen.height - 180f * s), 130f * s, ringTex);
        }
        string[] labels = { "PULAR", "AGARRAR", runToggle ? "CORRENDO" : "CORRER", reachToggle ? "MAOS+" : "MAOS" };
        for (int i = 0; i < 4; i++)
        {
            bool lit = (i == 0 && btnFinger[0] != -1) || (i == 1 && btnFinger[1] != -1) || (i == 2 && runToggle) || (i == 3 && reachToggle);
            DrawCircle(BtnCenter(i), BtnRadius(i), lit ? discTexOn : discTex);
            float r = BtnRadius(i);
            Vector2 c = BtnCenter(i);
            labelStyle.fontSize = Mathf.Max(11, (int)(30f * s));
            GUI.Label(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), labels[i], labelStyle);
        }
    }

    private void EnsureUi()
    {
        if (ringTex == null)
        {
            ringTex = SoftDisc(96, new Color(1f, 1f, 1f, 0.34f), true);
            discTex = SoftDisc(96, new Color(1f, 1f, 1f, 0.26f), false);
            discTexOn = SoftDisc(96, new Color(1f, 1f, 1f, 0.55f), false);
        }
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.alignment = TextAnchor.MiddleCenter;
            labelStyle.fontStyle = FontStyle.Bold;
        }
    }

    private void DrawCircle(Vector2 c, float radius, Texture2D tex)
    {
        GUI.DrawTexture(new Rect(c.x - radius, c.y - radius, radius * 2f, radius * 2f), tex, ScaleMode.StretchToFill, true);
    }

    private static Texture2D SoftDisc(int size, Color color, bool ring)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float center = (size - 1) * 0.5f;
        float max = size * 0.5f - 1.5f;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / max;
                float a;
                if (ring)
                {
                    a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.14f);
                    if (d > 1f) a = 0f;
                }
                else
                {
                    a = d < 0.86f ? 1f : Mathf.Clamp01((1f - d) / 0.14f);
                }
                pixels[y * size + x] = new Color(color.r, color.g, color.b, color.a * a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
