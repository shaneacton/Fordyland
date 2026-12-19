using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Moves the player and drives the 3D view's camera.
///
/// The player is one 4D cube with two rigidbodies: shape3 (the 3D view, x y z) and shape2 (the side view, q y).
/// Movement is velocity-driven on physics steps: W/S/A/D move in x/z relative to the camera, Z/X move in q, both
/// with quick acceleration and braking. Height is shared: gravity, jumping and landing are worked out once and given
/// to both bodies. The jump has coyote time, a buffer, a variable height (let go of Space early for a short hop) and
/// falls faster than it rises.
///
/// The camera orbits the cube (mouse, once the mouse is captured by a click; Esc frees it; right-drag looks while
/// it is free), follows smoothly and is pulled in when a wall is in the way.
/// </summary>
public class PlayerController : MonoBehaviour
{
    public Player player;
    public Transform cameraAnchor;

    // --- moving (units per second, and per second squared)
    const float moveSpeed = 6.5f;
    const float qSpeed = 6f;
    const float groundAccel = 60f, groundBrake = 80f;
    const float airAccel = 30f, airBrake = 14f;
    const float turnSpeed = 720f; // degrees per second the cube turns to face where it goes

    // --- jumping
    const float jumpHeight = 1.4f;
    const float timeToApex = 0.32f;
    const float fallGravityScale = 1.6f;   // falling is faster than rising
    const float shortHopGravityScale = 2.6f; // Space let go while still rising
    const float maxFallSpeed = 24f;
    const float coyoteTime = 0.12f;  // a jump still works this long after running off an edge
    const float jumpBuffer = 0.15f;  // Space pressed this long before landing still jumps

    const int airJumps = 1;              // jumps in mid-air before landing again (the double jump)
    const float airJumpHeight = 1.1f;    // a little lower than the jump from the ground
    const float airJumpWindow = 0.06f;   // a press in the air counts only right away, so it can't fire late

    static float Gravity { get { return 2f * jumpHeight / (timeToApex * timeToApex); } }
    static float JumpSpeed { get { return 2f * jumpHeight / timeToApex; } }
    static float AirJumpSpeed { get { return Mathf.Sqrt(2f * Gravity * airJumpHeight); } }

    // --- camera
    const float lookSensitivity = 2.2f; // degrees per mouse unit
    const float minPitch = -25f, maxPitch = 70f;
    const float cameraDistance = 3.2f;
    const float targetHeight = 0.35f;       // the camera looks this far above the cube
    const float followTimeFlat = 0.04f, followTimeUp = 0.12f;
    const float cameraRadius = 0.15f;
    const float maxCameraLag = 0.5f;

    // input, read every frame, used on physics steps
    Vector2 moveInput;
    float qInput;
    bool jumpHeld;
    float jumpPressedAt = -1f;

    // state
    bool ready;
    bool grounded;
    float lastGroundedAt = -1f;
    bool jumping;              // rising from a jump (for the short hop)
    int airJumpsLeft = airJumps;
    float yaw, pitch = 18f;
    Vector3 cameraTarget;
    Vector3 cameraTargetVelocity;
    float landingDip;          // the camera dips a little on a hard landing
    float fallSpeedLastStep;
    Vector4 lastPosition;
    Vector3 lastCarry;         // how fast the piece under you was carrying you last step

    static PhysicMaterial slippery;

    public static bool MouseCaptured { get { return Cursor.lockState == CursorLockMode.Locked; } }
    static PlayerController current;

    bool Init()
    {
        if (ready) return true;
        if (player == null || player.shape3 == null || player.shape2 == null || player.shape3.body == null || player.shape2.body == null) return false;

        if (slippery == null)
        {
            // so the cube never sticks to a wall it is pressed against, and stops only because we brake it
            slippery = new PhysicMaterial("Player (no friction)")
            {
                dynamicFriction = 0, staticFriction = 0, bounciness = 0,
                frictionCombine = PhysicMaterialCombine.Minimum, bounceCombine = PhysicMaterialCombine.Minimum
            };
        }
        foreach (Shape3DRenderer part in Parts())
        {
            Rigidbody b = part.body;
            b.useGravity = false;  // gravity is ours, shared by both bodies
            b.drag = 0;
            b.angularDrag = 0;
            b.interpolation = RigidbodyInterpolation.Interpolate;
            b.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            b.constraints = RigidbodyConstraints.FreezeRotation;
            part.meshCollider.material = slippery;
        }
        player.shape2.body.constraints |= RigidbodyConstraints.FreezePositionZ;

        // the camera no longer hangs off the cube, so it does not turn when the cube does
        if (cameraAnchor != null) cameraAnchor.SetParent(null, true);
        yaw = player.shape3.transform.eulerAngles.y;
        lastPosition = player.getPosition();
        cameraTarget = FollowPoint();
        ready = true;
        return true;
    }

    Shape3DRenderer[] Parts() { return new[] { player.shape3, player.shape2 }; }

    void OnEnable() { current = this; }

    void OnDisable()
    {
        // paused by Squench, or gone: give the mouse back
        FreeMouse();
    }

    static void FreeMouse()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // ------------------------------------------------------------------ input (every frame)

    void Update()
    {
        if (!Init()) return;
        if (LevelManager.MenuOpen)
        {
            FreeMouse();
            moveInput = Vector2.zero; qInput = 0; jumpHeld = false;
            return; // the level picker is open: the game stands still
        }

        moveInput = Vector2.zero;
        if (Input.GetKey(KeyCode.W)) moveInput.y += 1;
        if (Input.GetKey(KeyCode.S)) moveInput.y -= 1;
        if (Input.GetKey(KeyCode.D)) moveInput.x += 1;
        if (Input.GetKey(KeyCode.A)) moveInput.x -= 1;
        if (moveInput.sqrMagnitude > 1) moveInput.Normalize();

        qInput = 0;
        if (Input.GetKey(KeyCode.X)) qInput += 1;
        if (Input.GetKey(KeyCode.Z)) qInput -= 1;

        jumpHeld = Input.GetKey(KeyCode.Space);
        if (Input.GetKeyDown(KeyCode.Space)) jumpPressedAt = Time.time;

        // the mouse: a click in the game captures it, Esc frees it
        if (MouseCaptured && Input.GetKeyDown(KeyCode.Escape)) FreeMouse();
        else if (!MouseCaptured && Input.GetMouseButtonDown(0) && !OverHud(Input.mousePosition))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (MouseCaptured || Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * lookSensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * lookSensitivity, minPitch, maxPitch);
        }

        // where the bodies are now (interpolated between physics steps), as the 4D position everything is cut at
        Vector3 p3 = player.shape3.transform.position;
        Vector3 p2 = player.shape2.transform.position;
        player.recordPosition(new Vector4(p3.x, Mathf.Max(p3.y, p2.y), p3.z, p2.x));
        SceneRenderer.update2DMeshes();
        SceneRenderer.update3DMeshes();
    }

    static bool OverHud(Vector3 mouse)
    {
        if (LevelManager.singleton == null) return false;
        Vector2 m = new Vector2(mouse.x, Screen.height - mouse.y); // IMGUI counts from the top
        foreach (LevelManager.Part part in LevelManager.singleton.Parts())
            if (!part.isBackground && part.rect.Contains(m)) return true;
        return false;
    }

    // ------------------------------------------------------------------ moving (every physics step)

    void FixedUpdate()
    {
        if (!Init() || LevelManager.MenuOpen) return;
        float dt = Time.fixedDeltaTime;
        Rigidbody b3 = player.shape3.body, b2 = player.shape2.body;

        // One height for both bodies. Falling or resting, the one that is held up wins (the 4D cube stands on
        // whatever holds up either slice of it); rising, the one that hit a ceiling wins.
        Vector3 p3 = b3.position, p2 = b2.position;
        float vy3 = b3.velocity.y, vy2 = b2.velocity.y;
        bool rising = jumping || (vy3 > 0 && vy2 > 0);
        bool take3 = rising ? p3.y <= p2.y : p3.y >= p2.y;
        float y = take3 ? p3.y : p2.y;
        float vy = take3 ? vy3 : vy2;
        if (p3.y != y) b3.position = new Vector3(p3.x, y, p3.z);
        if (p2.y != y || p2.z != 0) b2.position = new Vector3(p2.x, y, 0);

        bool wasGrounded = grounded;
        Collider under3, under2;
        bool on3 = OnGround(player.shape3, out under3), on2 = OnGround(player.shape2, out under2);
        grounded = vy <= 0.01f && (on3 || on2);
        if (grounded)
        {
            lastGroundedAt = Time.time;
            jumping = false;
            airJumpsLeft = airJumps;
            if (!wasGrounded && fallSpeedLastStep > 6f) landingDip = Mathf.Min(0.25f, (fallSpeedLastStep - 6f) * 0.02f);
        }

        // jump: pressed a moment ago (buffer), and on the ground or only just off it (coyote time)
        if (jumpPressedAt >= 0 && Time.time - jumpPressedAt <= jumpBuffer && Time.time - lastGroundedAt <= coyoteTime)
        {
            vy = JumpSpeed;
            jumping = true;
            grounded = false;
            jumpPressedAt = -1f;
            lastGroundedAt = -1f;
        }
        // double jump: Space pressed just now in the air, once until the cube stands on something again
        else if (!grounded && airJumpsLeft > 0 && jumpPressedAt >= 0 && Time.time - jumpPressedAt <= airJumpWindow)
        {
            vy = AirJumpSpeed;
            jumping = true;
            airJumpsLeft--;
            jumpPressedAt = -1f;
        }

        // gravity: lighter going up while Space is held, heavier coming down
        float g = Gravity;
        if (vy < 0) { g *= fallGravityScale; jumping = false; }
        else if (vy > 0 && !(jumping && jumpHeld)) g *= shortHopGravityScale;
        if (!grounded) vy = Mathf.Max(vy - g * dt, -maxFallSpeed);
        else if (vy < 0) vy = 0;
        fallSpeedLastStep = -vy;

        // q, across the side view
        float vq = b2.velocity.x;
        float wishQ = qInput * qSpeed;
        vq = Mathf.MoveTowards(vq, wishQ, Rate(new Vector3(vq, 0, 0), new Vector3(wishQ, 0, 0), dt));
        b2.velocity = new Vector3(vq, vy, 0);

        // standing on a piece that drifts with q (the shuttle): moving in q moves it in 3D, and it takes you along
        Vector3 carry = Vector3.zero;
        if (grounded && on3)
        {
            Vector3 drift = LevelManager.DriftOf(under3) * vq;
            carry = new Vector3(drift.x, 0, drift.z);
        }

        // x and z, relative to where the camera looks (and to the piece under you, if it is carrying you)
        Quaternion facing = Quaternion.Euler(0, yaw, 0);
        Vector3 wish = facing * new Vector3(moveInput.x, 0, moveInput.y) * moveSpeed;
        Vector3 flat = new Vector3(b3.velocity.x, 0, b3.velocity.z) - lastCarry;
        flat = Vector3.MoveTowards(flat, wish, Rate(flat, wish, dt));
        lastCarry = carry;
        flat += carry;
        b3.velocity = new Vector3(flat.x, vy, flat.z);

        // the cube turns to face where it is going
        if (wish.sqrMagnitude > 0.01f)
        {
            Quaternion to = Quaternion.LookRotation(wish.normalized, Vector3.up);
            b3.MoveRotation(Quaternion.RotateTowards(b3.rotation, to, turnSpeed * dt));
        }
    }

    // how much the velocity may change this step: quick to speed up, quicker to stop, less in the air
    float Rate(Vector3 from, Vector3 to, float dt)
    {
        bool braking = to.sqrMagnitude < 0.0001f || Vector3.Dot(from, to) < 0;
        float rate = grounded ? (braking ? groundBrake : groundAccel) : (braking ? airBrake : airAccel);
        return rate * dt;
    }

    // something to stand on just under this body, in its own view
    bool OnGround(Shape3DRenderer part, out Collider under)
    {
        under = null;
        Collider own = part.meshCollider;
        if (own == null || !own.enabled || !part.gameObject.activeInHierarchy) return false;
        Bounds bounds = own.bounds;
        float radius = Mathf.Max(0.01f, Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f);
        float reach = bounds.extents.y - radius + 0.08f;
        int mask = 1 << part.gameObject.layer;
        foreach (RaycastHit hit in Physics.SphereCastAll(bounds.center, radius, Vector3.down, reach, mask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == own) continue;
            if (hit.distance == 0 && hit.point == Vector3.zero) continue; // started inside it: not something under us
            if (hit.normal.y > 0.55f) { under = hit.collider; return true; }
        }
        return false;
    }

    // ------------------------------------------------------------------ camera (every frame, after moving)

    Vector3 FollowPoint()
    {
        return player.shape3.transform.position + Vector3.up * targetHeight;
    }

    void LateUpdate()
    {
        if (!ready || LevelManager.MenuOpen) return;
        float dt = Time.deltaTime;

        Vector4 pos = player.getPosition();
        bool teleported = (pos - lastPosition).magnitude > 5f;
        lastPosition = pos;

        // follow: tight across the ground, softer up and down, so a jump does not jerk the view
        Vector3 goal = FollowPoint();
        if (teleported) { cameraTarget = goal; cameraTargetVelocity = Vector3.zero; landingDip = 0; }
        else
        {
            float x = Mathf.SmoothDamp(cameraTarget.x, goal.x, ref cameraTargetVelocity.x, followTimeFlat, Mathf.Infinity, dt);
            float yy = Mathf.SmoothDamp(cameraTarget.y, goal.y, ref cameraTargetVelocity.y, followTimeUp, Mathf.Infinity, dt);
            float z = Mathf.SmoothDamp(cameraTarget.z, goal.z, ref cameraTargetVelocity.z, followTimeFlat, Mathf.Infinity, dt);
            // never so far behind that a fast fall or jump leaves the cube out of view
            yy = Mathf.Clamp(yy, goal.y - maxCameraLag, goal.y + maxCameraLag);
            cameraTarget = new Vector3(x, yy, z);
        }
        landingDip = Mathf.MoveTowards(landingDip, 0, dt * 1.2f);

        Quaternion look = Quaternion.Euler(pitch, yaw, 0);
        Vector3 target = cameraTarget + Vector3.down * landingDip;
        float distance = cameraDistance;
        // a wall between the cube and the camera pulls the camera in
        RaycastHit hit;
        int mask = 1 << player.shape3.gameObject.layer;
        if (Physics.SphereCast(target, cameraRadius, look * Vector3.back, out hit, cameraDistance, mask, QueryTriggerInteraction.Ignore)
            && hit.collider != player.shape3.meshCollider)
            distance = Mathf.Max(0.4f, hit.distance);

        if (cameraAnchor != null)
        {
            cameraAnchor.position = target + look * Vector3.back * distance;
            cameraAnchor.rotation = look;
        }
        SceneRenderer.updateCameras(teleported);
    }

    // ------------------------------------------------------------------ the hint, and what Squench can point at

    static Rect HintRect()
    {
        float s = Mathf.Max(0.5f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
        Camera cam3 = SceneRenderer.singleton != null ? SceneRenderer.singleton.camera3D : null;
        Rect view = cam3 != null ? cam3.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
        float w = Mathf.Min(view.width - 24 * s, 360 * s), h = 36 * s;
        return new Rect(view.x + (view.width - w) / 2, Screen.height - view.y - h - 16 * s, w, h);
    }

    static bool ShowHint { get { return current != null && current.isActiveAndEnabled && current.ready &&!MouseCaptured && !LevelManager.MenuOpen; } }

    void OnGUI()
    {
        if (!ShowHint) return;
        Rect r = HintRect();
        Color was = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.45f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = was;
        var st = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.RoundToInt(17 * Mathf.Max(0.5f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f)))
        };
        GUI.Label(r, "Click to look around with the mouse", st);
    }

    /// <summary>What this draws over the game, for Squench to point at.</summary>
    public static List<LevelManager.Part> HudParts()
    {
        var parts = new List<LevelManager.Part>();
        if (ShowHint)
            parts.Add(new LevelManager.Part
            {
                id = "mouse-hint", name = "Hint: click to look around", kind = "text", rect = HintRect(),
                about = "{\"text\":\"Click to look around with the mouse\",\"shown\":\"while the mouse is free (Esc frees it)\",\"code\":\"Assets/Resources/Scripts/Player/PlayerController.cs\"}"
            });
        return parts;
    }
}
