using System;
using UnityEngine;

/// <summary>A position or movement in the 4D world. (The shapes themselves are made of Vec4, in Cells.)</summary>
public class Vector4
{
    public float x, y, z, q;

    internal static Vector4 zero { get => new Vector4(0, 0, 0, 0); }

    public float magnitude { get => Mathf.Sqrt(x * x + y * y + z * z + q * q); }
    public Vector4 normalised { get => this * (magnitude > 0 ? (1f / magnitude) : 0); }

    public Vector4(float x, float y, float z, float q)
    {
        this.x = x;
        this.y = y;
        this.z = z;
        this.q = q;
    }

    public float this[int index]
    {
        get
        {
            switch (index)
            {
                case 0: return x;
                case 1: return y;
                case 2: return z;
                case 3: return q;
                default: throw new IndexOutOfRangeException("no dimension " + index);
            }
        }
        set
        {
            switch (index)
            {
                case 0: x = value; break;
                case 1: y = value; break;
                case 2: z = value; break;
                case 3: q = value; break;
                default: throw new IndexOutOfRangeException("no dimension " + index);
            }
        }
    }

    internal Vector3 dropQ() { return new Vector3(x, y, z); }

    public static Vector4 operator +(Vector4 a, Vector4 b) { return new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.q + b.q); }
    public static Vector4 operator -(Vector4 a, Vector4 b) { return new Vector4(a.x - b.x, a.y - b.y, a.z - b.z, a.q - b.q); }
    public static Vector4 operator *(Vector4 a, float b) { return new Vector4(a.x * b, a.y * b, a.z * b, a.q * b); }

    public override string ToString() { return "Vector4(" + x + "," + y + "," + z + "," + q + ")"; }
}
