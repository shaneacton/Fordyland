using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Shape3DRenderer : MonoBehaviour
{
    public MeshFilter meshFilter;
    public MeshCollider meshCollider;
    public MeshRenderer meshRenderer;

    Mesh mesh;
    public Rigidbody body;

    static readonly List<Vector3> vertices = new List<Vector3>();
    static readonly List<Vector3> normals = new List<Vector3>();
    static readonly List<int> triangles = new List<int>();

    public Vector3 lastPhysicalPosition;

    public void start()
    {
        body = GetComponent<Rigidbody>();
    }

    public bool checkMovedPhysicallyAndUpdate() {
        if (transform.position != lastPhysicalPosition)
        {
            //Debug.Log(gameObject + " has moved from " + lastPhysicalPosition + " to " + transform.position);
            lastPhysicalPosition = transform.position * 1f;
            return true;
        }
        return false;
    }

    public void resetLastPhysicalposition(Vector3 newPhysicalPosition) {
        lastPhysicalPosition = newPhysicalPosition * 1f;
    }

    public void moveToPysicalPosition(Vector3 newPhysicalPosition, bool force = false, bool debug = false) {
        if (debug)
        {
            Debug.Log("moving to physical position: " + newPhysicalPosition + " last pos: " + lastPhysicalPosition);
        }
        newPhysicalPosition = newPhysicalPosition * 1;//deep copy
        resetLastPhysicalposition(newPhysicalPosition);
        if (force) {
            transform.position = newPhysicalPosition;
        }
        else
        {
            //if (debug)
            //{
            //    Debug.Log("using rb.move to go to " + newPhysicalPosition + " updated old pos to :" + lastPhysicalPosition);
            //}
            body.MovePosition(newPhysicalPosition);
        }
    }

    /// <summary>onlyMoved: the slice has the triangles that are shown now, only with their corners elsewhere.</summary>
    public void updateMesh(Slice slice, bool onlyMoved = false) {
        if (mesh == null) {
            mesh = new Mesh();
            mesh.MarkDynamic();
            meshFilter.mesh = mesh;
        }
        if (slice.IsEmpty && !gameObject.activeSelf && mesh.vertexCount == 0) return; // still nothing there
        gameObject.SetActive(!slice.IsEmpty);

        if (onlyMoved && mesh.vertexCount == slice.triangles.Count)
        {
            vertices.Clear();
            foreach (int i in slice.triangles) vertices.Add(slice.points[i]);
            mesh.SetVertices(vertices);
            mesh.RecalculateBounds();
            if (meshCollider.enabled) refreshCollider();
            return;
        }
        // every triangle gets its own corners, so that flat sides are shaded flat
        vertices.Clear();
        normals.Clear();
        triangles.Clear();
        for (int i = 0; i < slice.triangles.Count; i++)
        {
            vertices.Add(slice.points[slice.triangles[i]]);
            normals.Add(slice.normals[i / 3]);
            triangles.Add(i);
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);

        meshCollider.sharedMesh = null; // or the collider keeps the old slice
        // a piece nothing collides with (decorations) is never cooked into a collider: that would cost a lot every step
        if (!slice.IsEmpty && meshCollider.enabled) meshCollider.sharedMesh = mesh;
    }

    /// <summary>Gives the collider the current slice, once it has been switched on (Entity.configurePhysics).</summary>
    public void refreshCollider()
    {
        meshCollider.sharedMesh = null;
        if (mesh != null && gameObject.activeSelf && meshCollider.enabled) meshCollider.sharedMesh = mesh;
    }
}
