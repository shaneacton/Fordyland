using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerController : MonoBehaviour
{

    public Player player;
    public Transform cameraAnchor;
    private float movementSpeed = 6f;
    private float jumpSpeed = 6f;

    // Start is called before the first frame update
    void Start()
    {

    }

    // standing on something in the 3D slice: a short ray down from the cube's middle hits another 3D collider
    bool isGrounded()
    {
        Collider own = player.shape3.meshCollider;
        if (own == null || !own.enabled) return false;
        Bounds b = own.bounds;
        int mask = 1 << player.shape3.gameObject.layer;
        foreach (RaycastHit hit in Physics.RaycastAll(b.center, Vector3.down, b.extents.y + 0.15f, mask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != own) return true;
        }
        // on an edge the ray from the middle can miss; resting still on something counts too
        return Mathf.Abs(player.shape3.body.velocity.y) < 0.05f;
    }

    // Update is called once per frame
    void Update()
    {
        if (LevelManager.MenuOpen) return; // the level picker is open: the game stands still

        Vector4 keysMovement = Vector4.zero;
        if (Input.GetKey(KeyCode.Z))
        {
            keysMovement[3] -= 1;
        }
        if (Input.GetKey(KeyCode.X))
        {
            keysMovement[3] += 1;
        }

        if (Input.GetKey(KeyCode.A))
        {
            keysMovement[0] -= 1;
        }

        if (Input.GetKey(KeyCode.D))
        {
            keysMovement[0] += 1;
        }

        if (Input.GetKey(KeyCode.W))
        {
            keysMovement[2] += 1;
        }

        if (Input.GetKey(KeyCode.S))
        {
            keysMovement[2] -= 1;
        }



        keysMovement = keysMovement.normalised * Time.deltaTime * movementSpeed;
        Vector3[] localAxis = new Vector3[] { player.shape3.transform.right, player.shape3.transform.up, player.shape3.transform.forward };
        Vector4 realMovement = Vector4.zero;
        for (int i = 0; i < 3; i+=2)
        {//x and z
            Vector3 along = localAxis[i] * keysMovement[i];
            realMovement += new Vector4(along.x, along.y, along.z, 0);
        }
        realMovement[3]= keysMovement[3];//q   

        player.shape4.checkIfMovedPhysically();
        // each shape is cut again only if your place in its slice has changed
        SceneRenderer.update2DMeshes();
        SceneRenderer.update3DMeshes();

        if (Input.GetKeyDown(KeyCode.Space) && isGrounded())
        {
            // height is shared by both slices, so both bodies jump together
            foreach (Shape3DRenderer part in new Shape3DRenderer[] { player.shape3, player.shape2 })
            {
                Vector3 v = part.body.velocity;
                part.body.velocity = new Vector3(v.x, jumpSpeed, v.z);
            }
        }

        if (realMovement.magnitude > 0)
        {
            player.movePosition(realMovement);
        }

        Vector2 cameraMovement = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
        player.shape3.transform.RotateAroundLocal(player.shape3.transform.up, cameraMovement.x);
        cameraAnchor.transform.RotateAround(player.shape3.transform.right, -cameraMovement.y * Time.deltaTime);
        SceneRenderer.updateCameras();
    }
}
