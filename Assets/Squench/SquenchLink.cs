// Squench link: lets Squench pause the game, take pictures and ask what is on screen.
// It does nothing at all unless the SQUENCH_LINK environment variable is set.
// See SQUENCH.md in the project root.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEngine;

public class SquenchLink : MonoBehaviour
{
    static string linkAddress;
    static IntPtr gameWindow = IntPtr.Zero;

    TcpClient client;
    NetworkStream stream;
    Thread reader;
    readonly Queue<Dictionary<string, object>> inbox = new Queue<Dictionary<string, object>>();
    volatile bool closed;
    bool greeted;

    // Pause state
    static SquenchLink instance;
    /// <summary>Squench has stopped the game: its own input must do nothing (LevelManager reads this).</summary>
    public static bool IsPaused { get { return instance != null && instance.paused; } }
    bool paused;
    float timeScaleBeforePause = 1f;
    bool audioPausedBeforePause;
    readonly List<Behaviour> disabledForPause = new List<Behaviour>();

    // ------------------------------------------------------------------ start up

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    static void EarlyStart()
    {
        linkAddress = Environment.GetEnvironmentVariable("SQUENCH_LINK");
        if (string.IsNullOrEmpty(linkAddress)) return;
        HideWindow();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (string.IsNullOrEmpty(linkAddress)) return;
        HideWindow();
        Application.runInBackground = true;
        if (Environment.GetEnvironmentVariable("SQUENCH_CHECK") != null)
        {
            AudioListener.volume = 0f; // the game has no sounds, but stay silent in the check regardless
        }
        var go = new GameObject("Squench Link");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SquenchLink>();
    }

    IEnumerator Start()
    {
        // Connect once the first frame has been drawn.
        yield return new WaitForEndOfFrame();
        HideWindow();
        try
        {
            int colon = linkAddress.LastIndexOf(':');
            string host = linkAddress.Substring(0, colon);
            int port = int.Parse(linkAddress.Substring(colon + 1), CultureInfo.InvariantCulture);
            client = new TcpClient();
            client.NoDelay = true;
            client.Connect(host, port);
            stream = client.GetStream();
        }
        catch (Exception e)
        {
            Debug.LogError("Squench: could not connect to " + linkAddress + ": " + e.Message);
            Application.Quit();
            yield break;
        }

        reader = new Thread(ReadLoop) { IsBackground = true, Name = "Squench reader" };
        reader.Start();

        Send("{\"hello\":1,\"key\":" + Str(Environment.GetEnvironmentVariable("SQUENCH_KEY") ?? "") +
             ",\"name\":\"Fordyland\"}");
        greeted = true;

        var endOfFrame = new WaitForEndOfFrame();
        while (true)
        {
            yield return endOfFrame;
            if (closed) { Application.Quit(); yield break; }
            if (Time.captureFramerate > 0) // on a script's clock ("clock") the game waits for the script too, a frame for each question
                for (int i = 0; i < 50; i++) { lock (inbox) { if (inbox.Count > 0) break; } Thread.Sleep(1); }
            while (true)
            {
                Dictionary<string, object> msg;
                lock (inbox)
                {
                    if (inbox.Count == 0) break;
                    msg = inbox.Dequeue();
                }
                Handle(msg);
            }
        }
    }

    void Update()
    {
        if (!greeted) HideWindow(); // until Squench has the window, keep it out of sight
        if (paused) KeepPaused();
    }

    void OnApplicationQuit()
    {
        closed = true;
        try { if (client != null) client.Close(); } catch { }
    }

    // ------------------------------------------------------------------ connection

    void ReadLoop()
    {
        var buffer = new byte[8192];
        var line = new List<byte>();
        try
        {
            while (true)
            {
                int n = stream.Read(buffer, 0, buffer.Length);
                if (n <= 0) break;
                for (int i = 0; i < n; i++)
                {
                    if (buffer[i] == (byte)'\n')
                    {
                        string text = Encoding.UTF8.GetString(line.ToArray()).Trim();
                        line.Clear();
                        if (text.Length == 0) continue;
                        Dictionary<string, object> msg;
                        try { msg = MiniJson.ParseObject(text); }
                        catch (Exception e)
                        {
                            msg = new Dictionary<string, object> { { "__error", "bad JSON: " + e.Message } };
                        }
                        lock (inbox) inbox.Enqueue(msg);
                    }
                    else line.Add(buffer[i]);
                }
            }
        }
        catch { }
        closed = true;
    }

    void Send(string json)
    {
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json + "\n");
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }
        catch { closed = true; }
    }

    // ------------------------------------------------------------------ questions

    void Handle(Dictionary<string, object> msg)
    {
        object idObj;
        msg.TryGetValue("id", out idObj);
        string id = idObj == null ? "null" : MiniJson.Write(idObj);
        try
        {
            object err;
            if (msg.TryGetValue("__error", out err)) { Send("{\"id\":" + id + ",\"error\":" + Str((string)err) + "}"); return; }
            string what = msg.ContainsKey("do") ? msg["do"] as string : null;
            switch (what)
            {
                case "pause":
                    Pause();
                    Send("{\"id\":" + id + ",\"ok\":true}");
                    break;
                case "resume":
                    Resume();
                    Send("{\"id\":" + id + ",\"ok\":true}");
                    break;
                case "picture":
                    TakePicture(msg["file"] as string);
                    Send("{\"id\":" + id + ",\"ok\":true}");
                    break;
                case "things":
                {
                    var things = SquenchThings.List();
                    var sb = new StringBuilder("{\"id\":" + id + ",\"ok\":true,\"things\":[");
                    for (int i = 0; i < things.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append(things[i].ToJson());
                    }
                    sb.Append("]}");
                    Send(sb.ToString());
                    break;
                }
                case "pick":
                {
                    float x = Convert.ToSingle(msg["x"], CultureInfo.InvariantCulture);
                    float y = Convert.ToSingle(msg["y"], CultureInfo.InvariantCulture);
                    var thing = SquenchThings.Pick(x, y);
                    Send("{\"id\":" + id + ",\"ok\":true,\"thing\":" + (thing == null ? "null" : thing.ToJson()) + "}");
                    break;
                }
                case "screens":
                    // The level picker and the card at the end of a level (both LevelManager) are the screens besides play.
                    Send("{\"id\":" + id + ",\"ok\":true,\"screens\":[\"Level select\",\"Level complete\"]}");
                    break;
                case "screen":
                {
                    string name = msg.ContainsKey("name") ? msg["name"] as string : null;
                    if (name == "Level select" && LevelManager.singleton != null)
                    {
                        LevelManager.singleton.SetMenu(true);
                        StartCoroutine(AnswerAfterDrawn(id));
                    }
                    else if (name == "Level complete" && LevelManager.singleton != null)
                    {
                        LevelManager.singleton.ShowComplete();
                        StartCoroutine(AnswerAfterDrawn(id));
                    }
                    else
                        Send("{\"id\":" + id + ",\"error\":" + Str("Fordyland has no screen called '" + name + "': it has only play, 'Level select' and 'Level complete'") + "}");
                    break;
                }
                case "places":
                {
                    // What "play" takes, in the order they are played.
                    var sb = new StringBuilder("{\"id\":" + id + ",\"ok\":true,\"places\":[");
                    for (int i = 0; i < Levels.all.Length; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append(Str(Levels.all[i].name));
                    }
                    sb.Append("]}");
                    Send(sb.ToString());
                    break;
                }
                case "play":
                    StartCoroutine(PlayAt(id, msg.ContainsKey("at") ? msg["at"] as string : null,
                                          msg.ContainsKey("checkpoint") ? Convert.ToInt32(msg["checkpoint"]) : 0,
                                          msg.ContainsKey("goal") ? Convert.ToSingle(msg["goal"], CultureInfo.InvariantCulture) : 0,
                                          Spot(msg)));
                    break;
                case "where":
                {
                    // for scripts that play the game (moments, films): where the player is, on which level and past which checkpoint
                    var lm = LevelManager.singleton; var pc = PlayerController.current;
                    Vector4 at = pc != null ? pc.player.getPosition() : Vector4.zero;
                    var inv = CultureInfo.InvariantCulture;
                    Send("{\"id\":" + id + ",\"ok\":true,\"x\":" + at.x.ToString(inv) + ",\"y\":" + at.y.ToString(inv) + ",\"z\":" + at.z.ToString(inv) +
                         ",\"q\":" + at.q.ToString(inv) + ",\"t\":" + Time.time.ToString("0.####", inv) + ",\"grounded\":" + (pc != null && pc.Grounded ? "true" : "false") +
                         ",\"level\":" + (lm != null ? lm.current + 1 : 0) + ",\"checkpoint\":" + (lm != null ? lm.CheckpointsPassed : 0) +
                         ",\"finished\":" + (lm != null && lm.ReachedFinish ? "true" : "false") + ",\"respawns\":" + (lm != null ? lm.Respawns : 0) + ",\"waddlers\":[" + (lm != null ? lm.WaddlersNow() : "") + "],\"gems\":" + (lm != null && lm.Gems != null ? lm.Gems.Found : 0) +
                         ",\"gemsTotal\":" + (lm != null && lm.Gems != null ? lm.Gems.Total : 0) + ",\"yaw\":" + (SceneRenderer.singleton != null ? SceneRenderer.singleton.camera3D.transform.eulerAngles.y : 0).ToString("0.##", inv) + ",\"gemsLeft\":[" + (lm != null && lm.Gems != null ? lm.Gems.Left() : "") + "]}");
                    break;
                }
                case "put":
                    // for scripts that try a place again and again: play's x, y, z and q, in the level as it stands
                    LevelManager.singleton.PutAt(Spot(msg));
                    Send("{\"id\":" + id + ",\"ok\":true}");
                    break;
                case "clock":
                    // for scripts that climb and jump (Tools/climb-bot.mjs): every frame takes 1/fps of a second of the game's time
                    // however long it takes really, and comes when the script asks something, so that a busy computer changes
                    // nothing; 0 is real time again
                    Time.captureFramerate = msg.ContainsKey("fps") ? Convert.ToInt32(msg["fps"]) : 0;
                    Send("{\"id\":" + id + ",\"ok\":true}");
                    break;
                case "mode":
                    if ((msg.ContainsKey("mode") ? msg["mode"] as string : null) == "pc")
                        Send("{\"id\":" + id + ",\"ok\":true}");
                    else
                        Send("{\"id\":" + id + ",\"error\":\"Fordyland has only a PC version\"}");
                    break;
                default:
                    Send("{\"id\":" + id + ",\"error\":" + Str("unknown request: " + what) + "}");
                    break;
            }
        }
        catch (Exception e)
        {
            Send("{\"id\":" + id + ",\"error\":" + Str(e.GetType().Name + ": " + e.Message) + "}");
        }
    }

    // the place in "play" with x, y, z and q, or null when it doesn't have all four
    static Vector4 Spot(Dictionary<string, object> msg)
    {
        var v = new float[4]; string[] axes = { "x", "y", "z", "q" };
        for (int i = 0; i < 4; i++)
        {
            if (!msg.ContainsKey(axes[i])) return null;
            v[i] = Convert.ToSingle(msg[axes[i]], CultureInfo.InvariantCulture);
        }
        return new Vector4(v[0], v[1], v[2], v[3]);
    }

    /// <summary>Starts the level with this name, or this number (1 is the first), as if the player had picked it.</summary>
    IEnumerator PlayAt(string id, string at, int checkpoint = 0, float goal = 0, Vector4 spot = null)
    {
        while (LevelManager.singleton == null || !LevelManager.singleton.Ready) yield return null;
        var names = new List<string>();
        for (int i = 0; i < Levels.all.Length; i++)
        {
            if (string.Equals(Levels.all[i].name, at, StringComparison.OrdinalIgnoreCase) || (i + 1).ToString() == at)
            {
                LevelManager.singleton.Load(i);
                if (checkpoint > 0) LevelManager.singleton.StartAtCheckpoint(checkpoint); // for moments: play(level, { checkpoint: n })
                if (goal > 0) LevelManager.singleton.StartAtGoal(goal); // play(level, { goal: 5 }): 5 steps in front of its balloon
                if (spot != null) LevelManager.singleton.StartAt(spot); // play(level, { x: 0, y: 15, z: 0, q: -4 }): right there
                yield return AnswerAfterDrawn(id);
                yield break;
            }
            names.Add((i + 1) + " " + Levels.all[i].name);
        }
        Send("{\"id\":" + id + ",\"error\":" + Str("Fordyland has no level called '" + at + "'. Its levels: " + string.Join(", ", names.ToArray())) + "}");
    }

    IEnumerator AnswerAfterDrawn(string id)
    {
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        Send("{\"id\":" + id + ",\"ok\":true}");
    }

    // ------------------------------------------------------------------ pause

    void Pause()
    {
        if (paused) return;
        paused = true;
        timeScaleBeforePause = Time.timeScale;
        Time.timeScale = 0f;
        audioPausedBeforePause = AudioListener.pause;
        AudioListener.pause = true;
        KeepPaused();
    }

    // Everything that moves the game without using scaled time, and its input, is switched off.
    void KeepPaused()
    {
        foreach (var pc in FindObjectsOfType<PlayerController>())
        {
            if (pc.enabled)
            {
                pc.enabled = false;
                disabledForPause.Add(pc);
            }
        }
    }

    void Resume()
    {
        if (!paused) return;
        paused = false;
        foreach (var b in disabledForPause) if (b != null) b.enabled = true;
        disabledForPause.Clear();
        AudioListener.pause = audioPausedBeforePause;
        // the level picker keeps the game standing still, also when it was opened during the pause
        Time.timeScale = LevelManager.MenuOpen ? 0f : (timeScaleBeforePause == 0f ? 1f : timeScaleBeforePause);
    }

    // ------------------------------------------------------------------ picture

    void TakePicture(string file)
    {
        if (string.IsNullOrEmpty(file)) throw new Exception("no file given");
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        try
        {
            Color32[] px = shot.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i].a = 255;
            var opaque = new Texture2D(shot.width, shot.height, TextureFormat.RGB24, false);
            opaque.SetPixels32(px);
            opaque.Apply();
            byte[] png = opaque.EncodeToPNG();
            Destroy(opaque);
            string dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string temp = file + ".part";
            File.WriteAllBytes(temp, png);
            if (File.Exists(file)) File.Delete(file);
            File.Move(temp, file);
        }
        finally { Destroy(shot); }
    }

    // ------------------------------------------------------------------ window

    static void HideWindow()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        try
        {
            if (gameWindow == IntPtr.Zero) gameWindow = FindGameWindow();
            if (gameWindow != IntPtr.Zero && IsWindowVisible(gameWindow)) ShowWindow(gameWindow, 0 /* SW_HIDE */);
        }
        catch { }
#endif
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();

    static IntPtr FindGameWindow()
    {
        uint me = GetCurrentProcessId();
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (pid != me) return true;
            var sb = new StringBuilder(64);
            GetClassName(h, sb, sb.Capacity);
            if (sb.ToString() == "UnityWndClass") { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }
#endif

    // ------------------------------------------------------------------ json helpers

    public static string Str(string s) { return MiniJson.Write(s); }
}

// The things a player can point at, front first. Used by both "things" and "pick".
public static class SquenchThings
{
    public class Thing
    {
        public string id, name, kind;
        public Rect box;           // window fractions, from the top left
        public Camera camera;      // the view it is drawn in (null for the gap)
        public Collider[] colliders = new Collider[0];
        public Shape3DRenderer part; // its drawn slice, for things nothing collides with (decorations)
        public bool isBackground;
        public bool isHud;         // drawn over the views (LevelManager)
        public string about;       // JSON object

        public string ToJson()
        {
            return "{\"id\":" + MiniJson.Write(id) + ",\"name\":" + MiniJson.Write(name) + ",\"kind\":" + MiniJson.Write(kind) +
                   ",\"box\":[" + F(box.x) + "," + F(box.y) + "," + F(box.width) + "," + F(box.height) + "],\"about\":" + about + "}";
        }
    }

    static string F(float f) { return f.ToString("0.#####", CultureInfo.InvariantCulture); }

    public static List<Thing> List()
    {
        var result = new List<Thing>();
        var backgrounds = new List<Thing>();
        Camera cam3 = SceneRenderer.singleton != null ? SceneRenderer.singleton.camera3D : null;
        Camera cam2 = SceneRenderer.singleton != null ? SceneRenderer.singleton.camera2D : null;
        // Go by the 4D shape renderers rather than by Entity: an entity whose set-up stopped half way (an exception
        // while slicing its shape) still has its renderer and whatever mesh was made before it stopped.
        var entities = UnityEngine.Object.FindObjectsOfType<Shape4DRenderer>();

        // The HUD and the level picker are drawn over everything, so they come first.
        if (LevelManager.singleton != null)
        {
            float W = Screen.width, H = Screen.height;
            var hud = LevelManager.singleton.Parts();
            hud.InsertRange(0, PlayerController.HudParts());
            foreach (var part in hud)
            {
                Rect r = part.rect;
                float x0 = Mathf.Clamp(r.xMin, 0, W), x1 = Mathf.Clamp(r.xMax, 0, W);
                float y0 = Mathf.Clamp(r.yMin, 0, H), y1 = Mathf.Clamp(r.yMax, 0, H);
                if (x1 <= x0 || y1 <= y0) continue;
                result.Add(new Thing
                {
                    id = part.id, name = part.name, kind = part.kind, isHud = true, isBackground = part.isBackground,
                    box = new Rect(x0 / W, y0 / H, (x1 - x0) / W, (y1 - y0) / H), about = part.about
                });
            }
            // While the picker is open it covers the game, which stands dimmed behind it.
            if (LevelManager.MenuOpen) return result;
        }

        AddView(result, backgrounds, cam3, entities, false);
        AddView(result, backgrounds, cam2, entities, true);

        // The thin gap between the two views.
        if (cam3 != null && cam2 != null && cam3.enabled && cam2.enabled)
        {
            Rect a = cam3.rect, b = cam2.rect;
            Rect left = a.x <= b.x ? a : b, right = a.x <= b.x ? b : a;
            float gap = right.xMin - left.xMax;
            if (gap > 0.0005f)
            {
                result.Add(new Thing
                {
                    id = "view-divider", name = "Gap between the two views", kind = "divider",
                    box = new Rect(left.xMax, 0, gap, 1), isBackground = true,
                    about = "{\"what\":\"The strip between the 3D view and the side view; nothing is drawn there\"," +
                            "\"code\":\"Assets/Resources/Prefabs/Scenerenderer.prefab (camera viewport rects, overridden in Assets/Scenes/SampleScene.unity)\"}"
                });
            }
        }
        result.AddRange(backgrounds);
        return result;
    }

    static void AddView(List<Thing> result, List<Thing> backgrounds, Camera cam, Shape4DRenderer[] renderers, bool sideView)
    {
        if (cam == null || !cam.enabled || !cam.gameObject.activeInHierarchy) return;
        Rect view = ViewportToWindow(cam.rect);
        if (view.width <= 0 || view.height <= 0) return;
        string viewName = sideView ? "side view" : "3D view";
        string suffix = sideView ? "-side" : "-3d";

        var found = new List<KeyValuePair<float, Thing>>();
        foreach (var r4 in renderers)
        {
            if (r4 == null || !r4.gameObject.activeInHierarchy) continue;
            Entity e = r4.ownerEntity;
            if (e == null || !e.isActiveAndEnabled) continue;
            Shape3DRenderer part = sideView ? r4.shape2Rend : r4.shape3Rend;
            if (part == null || !part.gameObject.activeInHierarchy) continue;

            bool any = false, seen = false;
            Bounds bounds = new Bounds();
            var px = new PixelBox();
            Plane[] frustum = GeometryUtility.CalculateFrustumPlanes(cam);
            foreach (var r in part.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || (cam.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                Mesh mesh = null;
                if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) continue;
                    mesh = mf.sharedMesh;
                }
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                if (!GeometryUtility.TestPlanesAABB(frustum, r.bounds)) continue; // out of this view
                if (mesh != null && mesh.isReadable) ProjectMesh(cam, mesh, r.transform.localToWorldMatrix, px);
                else ProjectBounds(cam, r.bounds, px);
                seen = true;
            }
            if (!any || !seen) continue;
            Rect box;
            if (!px.ToWindow(cam, out box)) continue;

            bool isPlayer = e is Player;
            string kind = KindOf(e);
            string baseName = isPlayer ? "You (the tail-whip lemur)" : NiceName(e);
            var thing = new Thing
            {
                id = (isPlayer ? "player" : kind + "-" + e.GetInstanceID().ToString(CultureInfo.InvariantCulture)) + suffix,
                name = baseName + ", in the " + viewName,
                kind = kind,
                box = box,
                camera = cam,
                colliders = Array.FindAll(part.GetComponentsInChildren<Collider>(), c => c.enabled),
                part = part,
                about = About(e, part, sideView)
            };
            float dist = (bounds.ClosestPoint(cam.transform.position) - cam.transform.position).sqrMagnitude;
            if (isPlayer) dist = -1f; // the player is drawn in front of what it stands on
            found.Add(new KeyValuePair<float, Thing>(dist, thing));
        }
        found.Sort((a, b) => a.Key.CompareTo(b.Key));
        foreach (var kv in found) result.Add(kv.Value);

        backgrounds.Add(new Thing
        {
            id = sideView ? "side-view-background" : "3d-view-sky",
            name = sideView ? "Background of the side view" : "Sky in the 3D view",
            kind = "background",
            box = view,
            camera = cam,
            isBackground = true,
            about = "{\"view\":" + MiniJson.Write(sideView
                        ? "Side view: a slice through the 4th dimension (left-right is the 4th axis Q, up-down is height Y), seen from the side"
                        : "3D view: the ordinary 3D slice of the 4D world at the player's Q, seen from behind the player") +
                    ",\"clearColor\":" + MiniJson.Write(ColorUtility.ToHtmlStringRGB(cam.backgroundColor)) +
                    ",\"clearFlags\":" + MiniJson.Write(cam.clearFlags.ToString()) +
                    ",\"viewportRect\":" + MiniJson.Write(cam.rect.ToString()) +
                    ",\"code\":\"Assets/Resources/Scripts/Renderer/SceneRenderer.cs (camera follow), Assets/Resources/Prefabs/Scenerenderer.prefab (cameras), viewport rects overridden in Assets/Scenes/SampleScene.unity\"}"
        });
    }

    public static Thing Pick(float x, float y)
    {
        var things = List();
        Vector2 p = new Vector2(x, y);
        // The HUD and the level picker lie over the views.
        foreach (var t in things)
            if (t.isHud && !t.isBackground && t.box.Contains(p)) return t;
        foreach (var t in things)
            if (t.isHud && t.isBackground && t.box.Contains(p)) return t;
        // Which view is it in?
        Camera cam = null;
        foreach (var t in things)
            if (t.isBackground && t.camera != null && t.box.Contains(p)) { cam = t.camera; break; }

        if (cam != null)
        {
            // Exact: cast a ray from that view's camera through the point, and take the nearest thing it hits.
            Physics.SyncTransforms();
            Ray ray = cam.ScreenPointToRay(new Vector3(x * Screen.width, (1f - y) * Screen.height, 0));
            var hits = Physics.RaycastAll(ray, cam.farClipPlane, cam.cullingMask, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            Thing nearest = null; float nearestAt = float.MaxValue;
            foreach (var h in hits)
            {
                foreach (var t in things)
                    if (t.camera == cam && !t.isBackground && Array.IndexOf(t.colliders, h.collider) >= 0)
                    { nearest = t; nearestAt = h.distance; break; }
                if (nearest != null) break;
            }
            // things nothing collides with (decorations you walk through) are hit on their drawn triangles
            foreach (var t in things)
            {
                if (t.camera != cam || t.isBackground || t.colliders.Length > 0 || t.part == null) continue;
                float d;
                if (RayHitsMesh(ray, t.part, out d) && d < nearestAt) { nearest = t; nearestAt = d; }
            }
            if (nearest != null) return nearest;
            // A thing seen from inside, or without a collider: fall back to the drawn boxes, front first.
            foreach (var t in things)
                if (t.camera == cam && !t.isBackground && t.colliders.Length == 0 && t.box.Contains(p))
                    return t;
        }
        foreach (var t in things)
            if (t.isBackground && t.box.Contains(p)) return t;
        foreach (var t in things)
            if (t.box.Contains(p)) return t;
        return null;
    }

    // the nearest place the ray meets the part's drawn triangles (both faces count)
    static bool RayHitsMesh(Ray ray, Shape3DRenderer part, out float distance)
    {
        distance = float.MaxValue;
        var mf = part.meshFilter;
        if (mf == null || mf.sharedMesh == null || !part.gameObject.activeInHierarchy) return false;
        Mesh mesh = mf.sharedMesh;
        Vector3[] v = mesh.vertices;
        int[] tri = mesh.triangles;
        Matrix4x4 m = part.transform.localToWorldMatrix;
        for (int i = 0; i + 2 < tri.Length; i += 3)
        {
            Vector3 a = m.MultiplyPoint3x4(v[tri[i]]), b = m.MultiplyPoint3x4(v[tri[i + 1]]), c = m.MultiplyPoint3x4(v[tri[i + 2]]);
            Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(ray.direction, e2);
            float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-9f) continue;
            float f = 1f / det;
            Vector3 s0 = ray.origin - a;
            float u = f * Vector3.Dot(s0, h);
            if (u < 0 || u > 1) continue;
            Vector3 qv = Vector3.Cross(s0, e1);
            float w = f * Vector3.Dot(ray.direction, qv);
            if (w < 0 || u + w > 1) continue;
            float t = f * Vector3.Dot(e2, qv);
            if (t > 0 && t < distance) distance = t;
        }
        return distance < float.MaxValue;
    }

    static string KindOf(Entity e)
    {
        if (e is Player) return "player";
        var g = e.shapeGenerator;
        if (g is Path4) return "path";
        if (g is LevelPiece) return ((LevelPiece)g).kind;
        if (g is HyperCube) return "hypercube";
        if (g is OneWayShrinkingHyperRectangle) return "shrinking-block";
        if (g is HyperRectangle) return "block";
        return "shape";
    }

    static string NiceName(Entity e)
    {
        var g = e.shapeGenerator;
        if (g is Path4) return "Path";
        if (g is LevelPiece) return ((LevelPiece)g).displayName;
        if (g is HyperCube) return "4D cube";
        if (g is OneWayShrinkingHyperRectangle) return "Tapering 4D block";
        if (g is HyperRectangle) return "4D block";
        return "4D shape";
    }

    static string CodeOf(Entity e)
    {
        var g = e.shapeGenerator;
        string gen = g == null ? "" : "Assets/Resources/Scripts/Primatives/Generators/" + g.GetType().Name + ".cs, ";
        if (e is Player) return gen + "Assets/Resources/Scripts/Player/Player.cs, Assets/Resources/Scripts/Player/PlayerController.cs (movement, mouse look), Assets/Resources/Prefabs/Player Variant.prefab";
        if (g is LevelPiece && ((LevelPiece)g).kind == "gem") return "Assets/Resources/Scripts/Levels/GemPlaces.cs (where), Gems.cs (how it looks and is taken), Shaders/Gem.shader";
        if (g is LevelPiece) return "Assets/Resources/Scripts/Levels/Levels.cs (level " + (LevelManager.singleton != null ? LevelManager.singleton.current + 1 : 0) + ", '" + e.gameObject.name + "'; levels 3-8 are in Puzzles.cs), built by Assets/Resources/Scripts/Levels/LevelManager.cs";
        return gen + "Assets/Resources/Scripts/Entities/Entity.cs, placed in Assets/Scenes/SampleScene.unity as '" + e.gameObject.name + "'";
    }

    static string About(Entity e, Shape3DRenderer part, bool sideView)
    {
        Vector4 pos = e.getPosition();
        var sb = new StringBuilder("{");
        sb.Append("\"position4D\":{\"x\":" + F(pos.x) + ",\"y\":" + F(pos.y) + ",\"z\":" + F(pos.z) + ",\"q\":" + F(pos.q) + "}");
        sb.Append(",\"sceneObject\":" + MiniJson.Write(e.gameObject.name));
        sb.Append(",\"shape\":" + MiniJson.Write(e.shapeGenerator == null ? "none" : e.shapeGenerator.GetType().Name));
        sb.Append(",\"drawnAs\":" + MiniJson.Write(sideView
            ? "the slice of this 4D shape at the player's X and Z, shown in the side view (Q across, Y up)"
            : "the slice of this 4D shape at the player's Q, shown in the 3D view"));
        sb.Append(",\"useGravity\":" + (e.useGravity ? "true" : "false"));
        sb.Append(",\"isKinematic\":" + (e.isKinematic ? "true" : "false"));
        if (part.body != null) sb.Append(",\"velocity\":" + MiniJson.Write(part.body.velocity.ToString()));
        if (part.meshRenderer != null && part.meshRenderer.sharedMaterial != null)
            sb.Append(",\"material\":" + MiniJson.Write(part.meshRenderer.sharedMaterial.name));
        var mf = part.meshFilter;
        if (mf != null && mf.sharedMesh != null) sb.Append(",\"sliceVertices\":" + mf.sharedMesh.vertexCount);
        if (e is Player) sb.Append(",\"controls\":\"W/S forward/back, A/D left/right, Space to jump, Z/X (or L/P) along the 4th dimension, mouse to look, Tab for the level picker\"");
        sb.Append(",\"code\":" + MiniJson.Write(CodeOf(e)));
        sb.Append("}");
        return sb.ToString();
    }

    static Rect ViewportToWindow(Rect vp)
    {
        float x0 = Mathf.Clamp01(vp.xMin), x1 = Mathf.Clamp01(vp.xMax);
        float y0 = Mathf.Clamp01(vp.yMin), y1 = Mathf.Clamp01(vp.yMax);
        return new Rect(x0, 1f - y1, x1 - x0, y1 - y0);
    }

    // A box in window pixels (Unity's, from the bottom left), grown piece by piece, each piece cut to the view.
    public class PixelBox
    {
        public float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;

        // Adds a polygon given in camera space (already in front of the near plane), cut to the camera's view.
        public void AddPolygon(Camera cam, List<Vector3> camSpace)
        {
            if (camSpace.Count == 0) return;
            Matrix4x4 toWorld = cam.cameraToWorldMatrix;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var p in camSpace)
            {
                Vector3 s = cam.WorldToScreenPoint(toWorld.MultiplyPoint3x4(p));
                x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x);
                y0 = Mathf.Min(y0, s.y); y1 = Mathf.Max(y1, s.y);
            }
            Rect px = cam.pixelRect;
            x0 = Mathf.Max(x0, px.xMin); x1 = Mathf.Min(x1, px.xMax);
            y0 = Mathf.Max(y0, px.yMin); y1 = Mathf.Min(y1, px.yMax);
            if (x1 <= x0 || y1 <= y0) return; // this piece is outside the view
            minX = Mathf.Min(minX, x0); maxX = Mathf.Max(maxX, x1);
            minY = Mathf.Min(minY, y0); maxY = Mathf.Max(maxY, y1);
        }

        public bool ToWindow(Camera cam, out Rect box)
        {
            box = new Rect();
            if (maxX - minX < 0.5f || maxY - minY < 0.5f) return false;
            float W = Screen.width, H = Screen.height;
            box = new Rect(minX / W, 1f - maxY / H, (maxX - minX) / W, (maxY - minY) / H);
            return true;
        }
    }

    // Keeps the part of a camera-space polygon that lies in front of the near plane (the camera looks down -z).
    static List<Vector3> ClipNear(List<Vector3> poly, float near)
    {
        var o = new List<Vector3>(poly.Count + 2);
        for (int i = 0; i < poly.Count; i++)
        {
            Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
            float da = -a.z - near, db = -b.z - near;
            if (da >= 0) o.Add(a);
            if ((da < 0) != (db < 0)) o.Add(Vector3.Lerp(a, b, da / (da - db)));
        }
        return o;
    }

    // The drawn mesh, triangle by triangle, so that a large shape mostly out of view gets only the part that is seen.
    static void ProjectMesh(Camera cam, Mesh mesh, Matrix4x4 localToWorld, PixelBox px)
    {
        Matrix4x4 toCam = cam.worldToCameraMatrix * localToWorld;
        float near = cam.nearClipPlane + 0.001f;
        Vector3[] v = mesh.vertices;
        var cs = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++) cs[i] = toCam.MultiplyPoint3x4(v[i]);
        int[] tris = mesh.triangles;
        var poly = new List<Vector3>(3);
        for (int t = 0; t + 2 < tris.Length; t += 3)
        {
            poly.Clear();
            poly.Add(cs[tris[t]]); poly.Add(cs[tris[t + 1]]); poly.Add(cs[tris[t + 2]]);
            px.AddPolygon(cam, ClipNear(poly, near));
        }
    }

    // The same for a renderer without a mesh: its bounds' six faces.
    static void ProjectBounds(Camera cam, Bounds b, PixelBox px)
    {
        Matrix4x4 toCam = cam.worldToCameraMatrix;
        float near = cam.nearClipPlane + 0.001f;
        var cs = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
            cs[i] = toCam.MultiplyPoint3x4(c);
        }
        int[][] faces = { new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 } };
        foreach (var f in faces)
        {
            var poly = new List<Vector3> { cs[f[0]], cs[f[1]], cs[f[2]], cs[f[3]] };
            px.AddPolygon(cam, ClipNear(poly, near));
        }
    }
}

// A very small JSON reader and writer: enough for Squench's one-line questions.
public static class MiniJson
{
    public static Dictionary<string, object> ParseObject(string s)
    {
        int i = 0;
        object v = ParseValue(s, ref i);
        var d = v as Dictionary<string, object>;
        if (d == null) throw new Exception("not an object");
        return d;
    }

    static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

    static object ParseValue(string s, ref int i)
    {
        Ws(s, ref i);
        if (i >= s.Length) throw new Exception("unexpected end");
        char c = s[i];
        if (c == '{')
        {
            var d = new Dictionary<string, object>();
            i++; Ws(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Ws(s, ref i);
                string key = ParseString(s, ref i);
                Ws(s, ref i);
                if (s[i] != ':') throw new Exception("expected ':'");
                i++;
                d[key] = ParseValue(s, ref i);
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return d; }
                throw new Exception("expected ',' or '}'");
            }
        }
        if (c == '[')
        {
            var l = new List<object>();
            i++; Ws(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(ParseValue(s, ref i));
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return l; }
                throw new Exception("expected ',' or ']'");
            }
        }
        if (c == '"') return ParseString(s, ref i);
        if (s.Substring(i).StartsWith("true")) { i += 4; return true; }
        if (s.Substring(i).StartsWith("false")) { i += 5; return false; }
        if (s.Substring(i).StartsWith("null")) { i += 4; return null; }
        int start = i;
        while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
        if (start == i) throw new Exception("unexpected '" + c + "'");
        return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
    }

    static string ParseString(string s, ref int i)
    {
        if (s[i] != '"') throw new Exception("expected string");
        i++;
        var sb = new StringBuilder();
        while (s[i] != '"')
        {
            char c = s[i++];
            if (c == '\\')
            {
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
            else sb.Append(c);
        }
        i++;
        return sb.ToString();
    }

    public static string Write(object v)
    {
        if (v == null) return "null";
        if (v is bool) return (bool)v ? "true" : "false";
        if (v is double || v is float || v is int || v is long)
            return Convert.ToDouble(v).ToString("R", CultureInfo.InvariantCulture);
        string s = v.ToString();
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }
}
