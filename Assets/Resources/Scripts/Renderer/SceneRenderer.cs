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
    public static Vector3 camera2DOffset = new Vector3(0,0,-9); // close enough that the cube reads in the side view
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

    // Where the side view looks along q. It stays put while you move near the middle, so moving through the 4th
    // dimension (Z/X) shows as your cube moving across the side view, and follows only when you near its edge.
    static float? camera2Q;
    const float camera2FreeShare = 0.6f; // of the half-width of the side view, at your distance

    // Its height follows softly, so a jump moves the cube up the view instead of the whole world down.
    static float camera2Y, camera2YVelocity;
    const float camera2YFollowTime = 0.18f;

    public static void updateCameras(bool snap = false) {
        float playerQ = player.getPosition().q;
        float playerY = player.getPosition().y;
        float halfWidth = -camera2DOffset.z * Mathf.Tan(camera2.fieldOfView * 0.5f * Mathf.Deg2Rad) * camera2.aspect;
        float free = halfWidth * camera2FreeShare;
        bool jump = snap || !camera2Q.HasValue || Mathf.Abs(playerQ - camera2Q.Value) > halfWidth * 2; // start or teleport
        if (jump) { camera2Q = playerQ; camera2Y = playerY; camera2YVelocity = 0; }
        else
        {
            camera2Q = Mathf.Clamp(camera2Q.Value, playerQ - free, playerQ + free);
            camera2Y = Mathf.SmoothDamp(camera2Y, playerY, ref camera2YVelocity, camera2YFollowTime, Mathf.Infinity, Time.deltaTime);
        }
        camera2.transform.position = new Vector3(camera2Q.Value, camera2Y, 0) + camera2DOffset;
        //Debug.Log("setting cam3 pos to: " + player.playerController.cameraAnchor.transform.position);
        camera3.transform.position = player.playerController.cameraAnchor.transform.position;
        camera3.transform.rotation = player.playerController.cameraAnchor.transform.rotation;
    }
}
