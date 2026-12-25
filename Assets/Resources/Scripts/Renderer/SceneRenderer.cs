using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SceneRenderer : MonoBehaviour
{
    public static SceneRenderer singleton;

    public GameObject object4DRendererPrefabLink;
    public Player cameraEntity; // position of player
    HashSet<Entity> entities;

    public Camera camera2D;
    // How much of q the side view shows to each side of you, whatever the shape of the window. The ground is laid out for
    // this (Levels/Beds.cs): from everywhere you can stand, a wall or the far side of a gap is within it.
    public const float camera2Sees = 4.2f;
    const float camera2Nearest = 9; // in a very wide window: not closer than this, it shows more of q instead
    public Camera camera3D;

    public static Camera camera2 { get => singleton.camera2D; }
    public static Camera camera3 { get => singleton.camera3D; }
    private static Player player { get => singleton.cameraEntity; }


    internal static GameObject object4DRendererPrefab { get => singleton.object4DRendererPrefabLink; }

    internal static float q { get => singleton.cameraEntity.getPosition().q; }
    internal static float x { get => singleton.cameraEntity.getPosition().x; }
    internal static float y { get => singleton.cameraEntity.getPosition().y; }
    internal static float z { get => singleton.cameraEntity.getPosition().z; }



    // Start is called before the first frame update
    void Start()
    {
        //Debug.Log("starting scene renderer");
        entities = new HashSet<Entity>();
        singleton = this;
    }

    internal static void registerEntity(Entity entity)
    {
        singleton.entities.Add(entity);
    }

    internal static void unregisterEntity(Entity entity)
    {
        singleton.entities.Remove(entity);
    }

    public static void update3DMeshes()
    {
        //Debug.Log("updating q pos: " + player.position.q + " y pos: " + player.position.y);
        foreach (Entity entity in singleton.entities)
        {
            entity.shape4.update3DMesh(entity.positionType);
        }
    }

    public static void update2DMeshes()
    {
        foreach (Entity entity in singleton.entities)
        {
            entity.shape4.update2DMesh(entity.positionType);
        }
    }

    // Where the side view looks along q: centred on you, plus a small lead in the direction you move along q,
    // so you see a little more of what you are heading into. The lead eases in and out.
    static float? camera2Q;
    static float camera2QVelocity, lastPlayerQ, smoothedQSpeed;
    const float camera2LeadShare = 0.22f;   // of the half-width of the side view, at your distance, at full speed
    const float camera2LeadFullSpeed = 6f;  // q speed (units/s) at which the lead is full
    const float camera2LeadSmoothing = 12f; // how fast the measured q speed settles (1/s)
    const float camera2LeadTime = 0.3f;     // how long the camera takes to settle on its target (s)

    // Its height follows softly, so a jump moves the cube up the view instead of the whole world down.
    static float camera2Y, camera2YVelocity;
    const float camera2YFollowTime = 0.18f;

    public static void updateCameras(bool snap = false) {
        float playerQ = player.getPosition().q;
        float playerY = player.getPosition().y;
        // the narrower its part of the window, the further back it stands
        float widthAt1 = Mathf.Tan(camera2.fieldOfView * 0.5f * Mathf.Deg2Rad) * camera2.aspect;
        float distance = Mathf.Max(camera2Nearest, camera2Sees / Mathf.Max(widthAt1, 0.01f));
        float halfWidth = distance * widthAt1;
        float dt = Time.deltaTime;
        bool jump = snap || !camera2Q.HasValue || Mathf.Abs(playerQ - camera2Q.Value) > halfWidth * 2
                    || Mathf.Abs(playerQ - lastPlayerQ) > halfWidth; // start, respawn or teleport
        if (jump)
        {
            camera2Q = playerQ; camera2QVelocity = 0; smoothedQSpeed = 0;
            camera2Y = playerY; camera2YVelocity = 0;
        }
        else
        {
            if (dt > 0)
            {
                float qSpeed = (playerQ - lastPlayerQ) / dt;
                smoothedQSpeed += (qSpeed - smoothedQSpeed) * (1f - Mathf.Exp(-camera2LeadSmoothing * dt));
            }
            float lead = Mathf.Clamp(smoothedQSpeed / camera2LeadFullSpeed, -1f, 1f) * camera2LeadShare * halfWidth;
            camera2Q = Mathf.SmoothDamp(camera2Q.Value, playerQ + lead, ref camera2QVelocity, camera2LeadTime, Mathf.Infinity, dt);
            camera2Y = Mathf.SmoothDamp(camera2Y, playerY, ref camera2YVelocity, camera2YFollowTime, Mathf.Infinity, Time.deltaTime);
        }
        lastPlayerQ = playerQ;
        camera2.transform.position = new Vector3(camera2Q.Value, camera2Y, -distance);
        //Debug.Log("setting cam3 pos to: " + player.playerController.cameraAnchor.transform.position);
        camera3.transform.position = player.playerController.cameraAnchor.transform.position;
        camera3.transform.rotation = player.playerController.cameraAnchor.transform.rotation;
    }
}
