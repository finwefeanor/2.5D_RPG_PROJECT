// ============================================================
//  IceMesh.cs  -  Assets/Scripts/
//
//  Builds ice spikes in code (no model needed): GroundIce uses it
//  for the ring of Frost Nova, FrozenLook for the ice around a
//  frozen enemy's feet. All spikes of one effect are ONE mesh.
//
//  For the shader RPG/Ice Crystal every vertex carries, in uv:
//    xyz = the foot of its spike, w = when it grows (0 first, 1 last)
// ============================================================
using System.Collections.Generic;
using UnityEngine;

public class IceMesh
{
    private const int Sides = 5;
    private const float Buried = 0.12f;   // metres of the spike below its foot, so slopes show no gap

    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Vector4> feet = new List<Vector4>();
    private readonly List<int> triangles = new List<int>();

    // direction = where the tip points (any length); radius = half the thickness.
    public void AddSpike(Vector3 foot, Vector3 direction, float length, float radius, float delay)
    {
        direction.Normalize();
        Vector3 side = Vector3.Cross(direction, Mathf.Abs(direction.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 front = Vector3.Cross(side, direction);
        Vector4 tag = new Vector4(foot.x, foot.y, foot.z, Mathf.Clamp01(delay));

        Vector3 bottom = foot - direction * Buried;
        Vector3 shoulder = foot + direction * (length * 0.6f);
        Vector3 tip = foot + direction * length + side * (radius * 0.35f);   // off centre: looks grown, not built

        float turn = Random.value * Mathf.PI * 2f;
        for (int i = 0; i < Sides; i++)
        {
            Vector3 a = Around(side, front, turn, i);
            Vector3 b = Around(side, front, turn, i + 1);
            Vector3 low1 = bottom + a * radius, low2 = bottom + b * radius;
            Vector3 high1 = shoulder + a * (radius * 0.8f), high2 = shoulder + b * (radius * 0.8f);
            Vector3 outward = a + b;

            AddTriangle(low1, high1, high2, outward, tag);
            AddTriangle(low1, high2, low2, outward, tag);
            AddTriangle(high1, tip, high2, outward, tag);
        }
    }

    public Mesh Build(string meshName)
    {
        Mesh mesh = new Mesh { name = meshName };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, feet);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3 Around(Vector3 side, Vector3 front, float turn, int i)
    {
        float angle = turn + i * Mathf.PI * 2f / Sides;
        return side * Mathf.Cos(angle) + front * Mathf.Sin(angle);
    }

    // Own vertices per face = hard edges, like cut ice.
    private void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Vector4 tag)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        if (Vector3.Dot(normal, outward) < 0f)
        {
            Vector3 swap = b;
            b = c;
            c = swap;
            normal = -normal;
        }
        foreach (Vector3 v in new[] { a, b, c })
        {
            triangles.Add(vertices.Count);
            vertices.Add(v);
            normals.Add(normal);
            feet.Add(tag);
        }
    }
}
