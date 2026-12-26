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
/// The player does not aim the camera. Where it looks from comes from the level's camera route (CameraRoutes): every
/// point in a level gives a direction, pitch and distance that look along the way to the finish. The camera eases
/// towards that, follows smoothly and is pulled in when a wall is in the way.
/// </summary>
public class PlayerController : MonoBehaviour
{
    public Player player;
    public Transform cameraAnchor;

    // --- moving (units per second, and per second squared)
    const float moveSpeed = 6.5f;
    const float qSpeed = 6f;
    const float groundAccel = 80f, groundBrake = 115f;   // full speed in under a tenth of a second, stops quicker
    const float airAccel = 42f, airBrake = 24f;
    const float turnSpeed = 1500f; // degrees per second the cube turns to face where it goes

    // --- jumping
    const float jumpHeight = 1.4f;
    const float timeToApex = 0.32f;
    const float fallGravityScale = 1.6f;   // falling is faster than rising
    const float shortHopGravityScale = 2.6f; // Space let go while still rising
    const float maxFallSpeed = 24f;
    const float coyoteTime = 0.12f;  // a jump still works this long after running off an edge
    const float jumpBuffer = 0.15f;  // Space pressed this long before landing still jumps
    const float apexSpeed = 1.6f;          // slower than this up or down near the top of a jump...
    const float apexGravityScale = 0.45f;  // ...gravity eases off while Space is held: a short hang

    // corner nudges: a jump that only just clips a ledge's edge (or a ceiling's corner) is slid round it
    const float ledgeNudge = 0.4f;   // of the cube's height: lifted onto a ledge it misses by this little
    const float ceilingNudge = 0.45f; // of the cube's width: slid sideways round a ceiling corner

    const int airJumps = 1;              // jumps in mid-air before landing again (the double jump)
    const float airJumpHeight = 1.1f;    // a little lower than the jump from the ground
    const float airJumpWindow = 0.06f;   // a press in the air counts only right away, so it can't fire late

    // wall jump: in the air, pressing into a wall (in either view) and pressing Space kicks you up and off it
    const float wallJumpHeight = 1.3f;
    const float wallPushSpeed = 5.5f;    // away from the wall; what you had along it is kept
    const float whipBuffer = 0.2f, whipPause = 0.08f; // the tail whip: how early a press counts, and the rest between two
    const float wallJumpLock = 0.2f;     // this long after a wall jump, steering is weak, so the kick isn't undone
    const float wallReach = 0.12f;       // how close a wall must be to count as pressed against
    const float wallPressDot = 0.3f;     // how directly the input must point into the wall
    // the same wall again, without standing on anything or kicking off another wall in between: a weak kick, and the double
    // jump does not come back. So two walls take you up for as long as they last, and one wall never does
    const float wallAgainHeight = 0.35f;

    // squashing a waddler (Meadow.cs): a bounce off its head, higher while Space is held
    const float bounceHeight = 1.2f, bounceHeightHeld = 2.8f;

    static float Gravity { get { return 2f * jumpHeight / (timeToApex * timeToApex); } }
    static float JumpSpeed { get { return 2f * jumpHeight / timeToApex; } }
    static float AirJumpSpeed { get { return Mathf.Sqrt(2f * Gravity * airJumpHeight); } }
    static float WallJumpSpeed { get { return Mathf.Sqrt(2f * Gravity * wallJumpHeight); } }

    // --- camera (where it looks comes from the level's route: CameraRoutes)
    const float cameraTurnTime = 0.55f;  // how softly it turns to the direction the route gives
    const float cameraShapeTime = 0.8f;  // and changes pitch and distance
    const float cameraClimbTurnTime = 0.22f; // on a climb (Levels.Climb) it turns round the spire with you: closer behind
    const float targetHeight = 0.35f;       // the camera looks this far above the cube
    const float followTimeFlat = 0.04f, followTimeUp = 0.12f;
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
    float steer;               // the direction W goes: the camera's, or on a climb straight at the spire (CameraRoutes.Round)
    string kickedWall;         // the piece you last kicked off since you stood on something
    bool launched;             // thrown up by a spring (Spire.cs): as high whether Space is held or not
    float yaw, pitch = CameraRoutes.defaultPitch, cameraDistance = CameraRoutes.defaultDistance;
    float yawVelocity, pitchVelocity, distanceVelocity;
    Vector3 cameraTarget;
    Vector3 cameraTargetVelocity;
    float landingDip;          // the camera dips a little on a hard landing
    float fallSpeedLastStep;
    Vector4 lastPosition;
    Vector3 lastCarry;         // how fast the piece under you was carrying you last step
    Vector3 ridingDrift;       // how the piece you last stood on drifts in x and z with q: it still takes you along in a jump
    float lastQ;               // where the side view's body was last step
    float lastLift;            // how fast a rising piece under you was lifting you last step (Puzzles: rising pillars)
    float wallJumpLockUntil = -1f;
    float lastJumpAt = -10f;
    float whipPressedAt = -10f, whipStartedAt = -10f;
    PlayerFeel feel;           // squash and stretch, shadows and dust
    bool bouncePending;        // LevelManager squashed a waddler under you: bounce on the next step

    /// <summary>The player's controller, once it has started.</summary>
    public static PlayerController current;

    /// <summary>How fast the cube is moving up (negative: falling), in the 3D view.</summary>
    public float VerticalSpeed { get { return ready ? player.shape3.body.velocity.y : 0; } }

    /// <summary>The tail is whipping round (E, or X on a controller): it fells the waddlers it reaches (LevelManager.TailWhip).</summary>
    public bool Whipping { get { return ready && riding == null && Time.time - whipStartedAt < LemurTail.whirlTime; } }

    public bool TailPast(Vector4 away, bool alongQ) { return feel == null || feel.TailPast(away, alongQ); }

    public bool Grounded { get { return ready && grounded; } }

    /// <summary>What you stand on, in the 3D view and in the side view; null when nothing there holds you up.</summary>
    public Collider Under3 { get; private set; }
    public Collider Under2 { get; private set; }

    /// <summary>Bounce off something squashed under you: higher while Space is held. The double jump comes back.</summary>
    public void Bounce() { bouncePending = true; }

    // ------------------------------------------------------------------ the balloon ride at a finish (Balloon.cs)

    Levels.Finish riding;      // the finish whose balloon you are in: no control, no gravity, LevelManager moves you
    float rideGround;          // the height the ride began at
    const float rideCameraShare = 0.8f; // the camera rises this much of the way with the balloon
    const float rideCameraUp = 1.4f;    // and looks this much higher than usual, at the balloon's middle

    /// <summary>The balloon has you: your bodies stand still and only Ride moves them, until EndRide.</summary>
    public void BeginRide(Levels.Finish finish, float ground)
    {
        if (!Init()) return;
        riding = finish; rideGround = ground;
        foreach (Shape3DRenderer part in Parts())
        {
            part.body.velocity = Vector3.zero;
            part.body.interpolation = RigidbodyInterpolation.None;
            part.body.isKinematic = true;
        }
    }

    /// <summary>Where the balloon has you now; 'landed': you just dropped into the basket.</summary>
    public void Ride(Vector4 at, bool landed)
    {
        if (riding == null) return;
        player.teleport(at);
        if (landed) feel.Landed(7f);
    }

    /// <summary>Your control and gravity back, as though you had just been put where you are.</summary>
    public void EndRide()
    {
        if (riding == null) return;
        riding = null;
        foreach (Shape3DRenderer part in Parts())
        {
            part.body.isKinematic = false;
            part.body.interpolation = RigidbodyInterpolation.Interpolate;
            part.body.velocity = Vector3.zero;
        }
        jumpPressedAt = lastGroundedAt = -1f;
        jumping = grounded = bouncePending = false;
        fallSpeedLastStep = lastLift = 0; lastCarry = Vector3.zero;
        airJumpsLeft = airJumps;
        launched = false; kickedWall = null;
    }

    static PhysicMaterial slippery;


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
        RouteCamera(out yaw, out pitch, out cameraDistance);
        cameraTarget = FollowPoint();
        feel = PlayerFeel.For(player);
        current = this;
        ready = true;
        return true;
    }

    Shape3DRenderer[] Parts() { return new[] { player.shape3, player.shape2 }; }

    // ------------------------------------------------------------------ input (every frame)

    void Update()
    {
        if (!Init()) return;
        if (LevelManager.MenuOpen)
        {
            moveInput = Vector2.zero; qInput = 0; jumpHeld = false;
            return; // the level picker is open: the game stands still
        }

        moveInput = Vector2.zero;
        if (Input.GetKey(KeyCode.W)) moveInput.y += 1;
        if (Input.GetKey(KeyCode.S)) moveInput.y -= 1;
        if (Input.GetKey(KeyCode.D)) moveInput.x += 1;
        if (Input.GetKey(KeyCode.A)) moveInput.x -= 1;
        moveInput += Pad.Move; // a controller's stick keeps how far it is pushed, so it can walk slowly
        if (moveInput.sqrMagnitude > 1) moveInput.Normalize();

        qInput = 0;
        // X or P forward along q, Z or L back (two pairs, for either hand); on a controller the D-pad, right stick or LB/RB
        if (Input.GetKey(KeyCode.X) || Input.GetKey(KeyCode.P)) qInput += 1;
        if (Input.GetKey(KeyCode.Z) || Input.GetKey(KeyCode.L)) qInput -= 1;
        qInput = Mathf.Clamp(qInput + Pad.Q, -1, 1);

        jumpHeld = Input.GetKey(KeyCode.Space) || Pad.JumpHeld;
        if (Input.GetKeyDown(KeyCode.Space) || Pad.JumpPressed) jumpPressedAt = Time.time;

        // the tail whip, on the ground or in the air; it changes nothing about how you move. Pressed a little early, it comes
        // as soon as the last one is through
        if (Input.GetKeyDown(KeyCode.E) || Pad.WhipPressed) whipPressedAt = Time.time;
        if (riding == null && Time.time - whipPressedAt < whipBuffer && Time.time - whipStartedAt >= LemurTail.whirlTime + whipPause)
        {
            whipPressedAt = -10f;
            whipStartedAt = Time.time;
            feel.Whirl();
        }

        // where the bodies are now (interpolated between physics steps), as the 4D position everything is cut at
        Vector3 p3 = player.shape3.transform.position;
        Vector3 p2 = player.shape2.transform.position;
        player.recordPosition(new Vector4(p3.x, Mathf.Max(p3.y, p2.y), p3.z, p2.x));
        SceneRenderer.update2DMeshes();
        SceneRenderer.update3DMeshes();
    }

    // ------------------------------------------------------------------ moving (every physics step)

    void FixedUpdate()
    {
        if (!Init() || LevelManager.MenuOpen || riding != null) return;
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
        // riding a rising pillar up counts as standing on it
        grounded = vy <= 0.01f + Mathf.Max(0, lastLift) && (on3 || on2);
        // and so does running up onto one: physics pushes you up its slope before anything here has lifted you
        if (!grounded && !jumping && (on3 || on2))
        {
            float slope = Mathf.Max(LevelManager.DriftOf(under3).y * b2.velocity.x, LevelManager.DriftOf(under2).y * b2.velocity.x);
            grounded = slope > 0.01f && vy <= slope + 1f;
        }
        Under3 = grounded && on3 ? under3 : null; Under2 = grounded && on2 ? under2 : null;
        lastLift = 0;
        if (grounded)
        {
            lastGroundedAt = Time.time;
            jumping = launched = false;
            airJumpsLeft = airJumps;
            kickedWall = null;
            if (!wasGrounded && fallSpeedLastStep > 6f) landingDip = Mathf.Min(0.25f, (fallSpeedLastStep - 6f) * 0.02f);
            if (!wasGrounded && fallSpeedLastStep > 1.5f) feel.Landed(fallSpeedLastStep);
        }

        // where W/A/S/D asks to go, relative to where the camera looks
        Quaternion facing = Quaternion.Euler(0, Climbing ? steer : yaw, 0);
        Vector3 wish = facing * new Vector3(moveInput.x, 0, moveInput.y) * moveSpeed;
        Vector3 wall3 = Vector3.zero, wall2 = Vector3.zero; // the walls kicked off this step, if any
        string kicking = null;                              // and the name of the piece kicked
        float spring = grounded ? LevelManager.TakeSpring(Under3, Under2) : 0;

        // a spring under you (Spire.cs) throws you up, higher than any jump of your own
        if (spring > 0)
        {
            vy = Mathf.Sqrt(2f * Gravity * spring);
            jumping = launched = true;
            grounded = false;
            jumpPressedAt = lastGroundedAt = -1f;
            lastJumpAt = Time.time;
            feel.Jumped(PlayerFeel.Jump.Ground);
        }
        // jump: pressed a moment ago (buffer), and on the ground or only just off it (coyote time)
        else if (jumpPressedAt >= 0 && Time.time - jumpPressedAt <= jumpBuffer && Time.time - lastGroundedAt <= coyoteTime)
        {
            vy = JumpSpeed;
            jumping = true;
            grounded = false;
            jumpPressedAt = -1f;
            lastGroundedAt = -1f;
            lastJumpAt = Time.time;
            feel.Jumped(PlayerFeel.Jump.Ground);
        }
        // wall jump: in the air, pushing into a wall in the 3D view (W/A/S/D) or the side view (Z/X)
        else if (!grounded && jumpPressedAt >= 0 && Time.time - jumpPressedAt <= jumpBuffer
                 && (WallContact(player.shape3, wish, out wall3, ref kicking) | WallContact(player.shape2, new Vector3(qInput, 0, 0), out wall2, ref kicking)))
        {
            bool again = kicking != null && kicking == kickedWall;
            vy = again ? Mathf.Sqrt(2f * Gravity * wallAgainHeight) : WallJumpSpeed;
            jumping = true; launched = false;
            if (!again) airJumpsLeft = airJumps; // a fresh double jump after every kick off another wall
            kickedWall = kicking;
            jumpPressedAt = -1f;
            wallJumpLockUntil = Time.time + wallJumpLock;
            lastJumpAt = Time.time;
            feel.WallKick(wall3, wall2);
        }
        // double jump: Space pressed just now in the air, once until the cube stands on something again
        else if (!grounded && airJumpsLeft > 0 && jumpPressedAt >= 0 && Time.time - jumpPressedAt <= airJumpWindow)
        {
            vy = Mathf.Max(vy, AirJumpSpeed); // early in a spring's throw it costs nothing of that
            jumping = true;
            airJumpsLeft--;
            jumpPressedAt = -1f;
            lastJumpAt = Time.time;
            feel.Jumped(PlayerFeel.Jump.Air);
        }

        // a bounce off a squashed waddler: like a jump, so letting go of Space early cuts it short
        if (bouncePending)
        {
            bouncePending = false;
            vy = jumpHeld ? Mathf.Sqrt(2f * Gravity * bounceHeightHeld) : Mathf.Sqrt(2f * Gravity * shortHopGravityScale * bounceHeight);
            jumping = true;
            grounded = launched = false;
            airJumpsLeft = airJumps;
            kickedWall = null;
            lastGroundedAt = -1f;
            lastJumpAt = Time.time;
            feel.Jumped(PlayerFeel.Jump.Ground);
        }

        // gravity: lighter going up while Space is held, heavier coming down, and a short hang at the top
        float g = Gravity;
        bool nearApex = !grounded && jumpHeld && Mathf.Abs(vy) < apexSpeed && Time.time - lastJumpAt < 1.5f;
        if (vy < 0) { g *= fallGravityScale; jumping = launched = false; }
        else if (vy > 0 && !launched && !(jumping && (jumpHeld || Time.time < wallJumpLockUntil))) g *= shortHopGravityScale; // a tap is enough for a kick off a wall
        if (nearApex) g = Gravity * apexGravityScale;
        if (!grounded) vy = Mathf.Max(vy - g * dt, -maxFallSpeed);
        else if (vy < 0) vy = 0;
        fallSpeedLastStep = -vy;

        // q, across the side view
        float vq = b2.velocity.x;
        float wishQ = qInput * qSpeed;
        if (wall2 != Vector3.zero) vq = Mathf.Sign(wall2.x) * wallPushSpeed;
        else vq = Mathf.MoveTowards(vq, wishQ, Rate(new Vector3(vq, 0, 0), new Vector3(wishQ, 0, 0), dt));
        // standing on a piece whose height changes with q (a rising pillar): moving in q lifts or lowers you with it
        if (grounded)
        {
            float lift = (on3 ? LevelManager.DriftOf(under3).y : 0);
            if (lift == 0 && on2) lift = LevelManager.DriftOf(under2).y;
            if (lift != 0) { vy = lift * vq; lastLift = vy; }
        }
        b2.velocity = new Vector3(vq, vy, 0);

        // standing on a piece that drifts with q (the shuttle): moving in q moves it in 3D, and it takes you along. In a
        // jump off it too, so you come down on it again past a low wall or a gap (Beds.cs). Held up by a low wall in the
        // side view you don't get anywhere in q, so nothing carries you
        // (on a piece that also rises with q it is the side view's slope that holds you up, a little off the 3D one)
        if (grounded) { Vector3 d = LevelManager.DriftOf(on3 ? under3 : under2); ridingDrift = new Vector3(d.x, 0, d.z); }
        else ridingDrift = LevelManager.DriftAlong(ridingDrift, p2.x);
        bool heldUp = Mathf.Abs(p2.x - lastQ) < 0.004f;
        lastQ = p2.x;
        Vector3 carry = heldUp ? Vector3.zero : ridingDrift * vq;

        // x and z, relative to where the camera looks (and to the piece under you, if it is carrying you)
        Vector3 flat = new Vector3(b3.velocity.x, 0, b3.velocity.z) - lastCarry;
        if (wall3 != Vector3.zero)
            flat = flat - Vector3.Dot(flat, wall3) * wall3 + wall3 * wallPushSpeed; // keep what ran along the wall
        else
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

        // corner nudges, in the air: in the 3D view along where the cube is going, in the side view along q
        if (!grounded)
        {
            Vector3 go3 = flat.sqrMagnitude > 0.25f ? flat : wish;
            float lift = LedgeLift(player.shape3, go3, dt);
            if (lift == 0 && Mathf.Abs(vq) > 0.5f) lift = LedgeLift(player.shape2, new Vector3(vq, 0, 0), dt);
            if (lift > 0)
            {
                // both slices share one height, so both go up
                b3.position += Vector3.up * lift;
                b2.position += Vector3.up * lift;
                if (vy < 0) { b3.velocity = new Vector3(b3.velocity.x, 0, b3.velocity.z); b2.velocity = new Vector3(b2.velocity.x, 0, 0); }
            }
            if (vy > 0)
            {
                Vector3 shift = CeilingShift(player.shape3, vy * dt, new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back });
                if (shift != Vector3.zero) b3.position += shift;
                shift = CeilingShift(player.shape2, vy * dt, new[] { Vector3.right, Vector3.left });
                if (shift != Vector3.zero) b2.position += shift;
            }
        }
    }

    // ------------------------------------------------------------------ corner nudges

    // is this body, moved by 'offset', inside something solid in its own view?
    static bool Blocked(Shape3DRenderer part, Vector3 offset)
    {
        Collider own = part.meshCollider;
        Mesh mesh = part.meshFilter.sharedMesh;
        if (own == null || !own.enabled || mesh == null || !part.gameObject.activeInHierarchy) return false;
        // where physics has it (the transform is interpolated between steps)
        Rigidbody b = part.body;
        Vector3 centre = b.position + b.rotation * mesh.bounds.center + offset;
        Vector3 half = mesh.bounds.extents * 0.96f;
        foreach (Collider c in Physics.OverlapBox(centre, half, b.rotation, 1 << part.gameObject.layer, QueryTriggerInteraction.Ignore))
            if (c != own) return true;
        return false;
    }

    // moving 'go' this step runs the cube's bottom edge into a ledge it only just misses: how far up to lift it on
    static float LedgeLift(Shape3DRenderer part, Vector3 go, float dt)
    {
        go.y = 0;
        if (go.sqrMagnitude < 0.25f || part.meshFilter.sharedMesh == null) return 0;
        Vector3 ahead = go.normalized * (go.magnitude * dt + 0.02f);
        if (!Blocked(part, ahead) || Blocked(part, Vector3.zero)) return 0;
        float height = part.meshFilter.sharedMesh.bounds.size.y;
        for (int i = 1; i <= 4; i++)
        {
            float up = height * ledgeNudge * i / 4f;
            if (!Blocked(part, Vector3.up * up) && !Blocked(part, ahead + Vector3.up * up)) return up;
        }
        return 0;
    }

    // rising, the cube's top clips a ceiling's corner: how far sideways to slide it so it goes up past it
    static Vector3 CeilingShift(Shape3DRenderer part, float rise, Vector3[] sides)
    {
        if (part.meshFilter.sharedMesh == null) return Vector3.zero;
        Vector3 up = Vector3.up * (rise + 0.02f);
        if (!Blocked(part, up) || Blocked(part, Vector3.zero)) return Vector3.zero;
        float width = part.meshFilter.sharedMesh.bounds.size.x;
        for (int i = 1; i <= 3; i++)
        {
            float s = width * ceilingNudge * i / 3f;
            foreach (Vector3 side in sides)
                if (!Blocked(part, side * s) && !Blocked(part, side * s + up)) return side * s;
        }
        return Vector3.zero;
    }

    // how much the velocity may change this step: quick to speed up, quicker to stop, less in the air
    float Rate(Vector3 from, Vector3 to, float dt)
    {
        bool braking = to.sqrMagnitude < 0.0001f || Vector3.Dot(from, to) < 0;
        float rate = grounded ? (braking ? groundBrake : groundAccel) : (braking ? airBrake : airAccel);
        if (!grounded && Time.time < wallJumpLockUntil) rate = airAccel * 0.2f; // just kicked off a wall
        return rate * dt;
    }

    // a wall right beside this body, in its own view, in the direction the input pushes; wall is its flat normal
    // and 'piece' the name of what it belongs to (an island and the rock under it are one wall)
    bool WallContact(Shape3DRenderer part, Vector3 push, out Vector3 wall, ref string piece)
    {
        wall = Vector3.zero;
        push.y = 0;
        if (push.sqrMagnitude < 0.01f) return false;
        Vector3 dir = push.normalized;
        Collider own = part.meshCollider;
        if (own == null || !own.enabled || !part.gameObject.activeInHierarchy) return false;
        Bounds bounds = own.bounds;
        Vector3 e = bounds.extents;
        float radius = Mathf.Max(0.01f, Mathf.Min(e.x, Mathf.Min(e.y, e.z)) * 0.8f);
        float reach = Mathf.Abs(dir.x) * e.x + Mathf.Abs(dir.z) * e.z - radius + wallReach;
        int mask = 1 << part.gameObject.layer;
        float best = wallPressDot; // in a corner it is the wall you push into most that you kick off
        foreach (RaycastHit hit in Physics.SphereCastAll(bounds.center, radius, dir, reach, mask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == own) continue;
            if (hit.distance == 0 && hit.point == Vector3.zero) continue; // started inside it
            if (hit.normal.y > 0.5f || hit.normal.y < -0.75f) continue;   // a floor or a ceiling, not a wall (rock that leans out over you is)
            Vector3 n = new Vector3(hit.normal.x, 0, hit.normal.z).normalized;
            float press = Vector3.Dot(dir, -n);
            if (press < best) continue;                                   // not pushing into it
            best = press;
            wall = n;
            var shape = hit.collider.GetComponentInParent<Shape4DRenderer>();
            piece = shape != null && shape.ownerEntity != null ? SeeThrough.Whole(shape.ownerEntity.gameObject.name) : null;
            // in the side view the two sides of a gap are two walls, also when both are the same island's
            if (piece != null && part == player.shape2) piece += n.x > 0 ? " +q" : " -q";
        }
        return wall != Vector3.zero;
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

    static bool Climbing
    {
        get
        {
            LevelManager m = LevelManager.singleton;
            return Levels.all[Mathf.Clamp(m != null ? m.current : 0, 0, Levels.all.Length - 1)].climb != null;
        }
    }

    // what the level's camera route asks for where the player is now
    void RouteCamera(out float wantYaw, out float wantPitch, out float wantDistance)
    {
        wantYaw = yaw;
        int i = LevelManager.singleton != null ? LevelManager.singleton.current : 0;
        Levels.Level level = Levels.all[Mathf.Clamp(i, 0, Levels.all.Length - 1)];
        Vector3 p3 = player.shape3.transform.position;
        if (level.climb != null) CameraRoutes.Round(level, p3.x, p3.y, p3.z, player.shape2.transform.position.x, ref steer, out wantYaw, out wantPitch, out wantDistance);
        else CameraRoutes.At(level, p3.x, p3.z, player.shape2.transform.position.x, ref wantYaw, out wantPitch, out wantDistance);
        if (riding != null)
        {
            wantPitch = Mathf.Min(wantPitch, riding.viewPitch) - 5;
            wantDistance = Mathf.Max(wantDistance, riding.rideDistance);
        }
    }

    Vector3 FollowPoint()
    {
        Vector3 at = player.shape3.transform.position + Vector3.up * targetHeight;
        // a ride: it rises a little less than the balloon does, so you see yourself lift off
        if (riding != null) at.y = Mathf.Lerp(rideGround, at.y, rideCameraShare) + rideCameraUp;
        return at;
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
        float wantYaw, wantPitch, wantDistance;
        RouteCamera(out wantYaw, out wantPitch, out wantDistance);
        if (teleported)
        {
            cameraTarget = goal; cameraTargetVelocity = Vector3.zero; landingDip = 0;
            yaw = wantYaw; pitch = wantPitch; cameraDistance = wantDistance;
            yawVelocity = pitchVelocity = distanceVelocity = 0; ridingDrift = Vector3.zero;
            launched = false; kickedWall = null;
        }
        else
        {
            float x = Mathf.SmoothDamp(cameraTarget.x, goal.x, ref cameraTargetVelocity.x, followTimeFlat, Mathf.Infinity, dt);
            float yy = Mathf.SmoothDamp(cameraTarget.y, goal.y, ref cameraTargetVelocity.y, followTimeUp, Mathf.Infinity, dt);
            float z = Mathf.SmoothDamp(cameraTarget.z, goal.z, ref cameraTargetVelocity.z, followTimeFlat, Mathf.Infinity, dt);
            // never so far behind that a fast fall or jump leaves the cube out of view
            yy = Mathf.Clamp(yy, goal.y - maxCameraLag, goal.y + maxCameraLag);
            cameraTarget = new Vector3(x, yy, z);
            yaw = Mathf.SmoothDampAngle(yaw, wantYaw, ref yawVelocity, Climbing ? cameraClimbTurnTime : cameraTurnTime, Mathf.Infinity, dt);
            pitch = Mathf.SmoothDamp(pitch, wantPitch, ref pitchVelocity, cameraShapeTime, Mathf.Infinity, dt);
            cameraDistance = Mathf.SmoothDamp(cameraDistance, wantDistance, ref distanceVelocity, cameraShapeTime, Mathf.Infinity, dt);
        }
        landingDip = Mathf.MoveTowards(landingDip, 0, dt * 1.2f);

        Quaternion look = Quaternion.Euler(pitch, yaw, 0);
        Vector3 target = cameraTarget + Vector3.down * landingDip;
        if (cameraAnchor != null)
        {
            cameraAnchor.position = target + look * Vector3.back * cameraDistance;
            cameraAnchor.rotation = look;
            // never closer for a wall, so the level stays in view: what stands in between turns see-through
            SeeThrough.UpdateFrom(cameraAnchor.position, target, player.shape3.transform.position,
                                  1 << player.shape3.gameObject.layer, player.shape3.meshCollider);
        }
        SceneRenderer.updateCameras(teleported);
    }

    // ------------------------------------------------------------------ what Squench can point at

    /// <summary>What this draws over the game, for Squench to point at: nothing now (the camera needs no hint).</summary>
    public static List<LevelManager.Part> HudParts() { return new List<LevelManager.Part>(); }
}
