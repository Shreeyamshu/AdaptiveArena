using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AdaptiveArena.EditorTools
{
    // Batch scenery into two stationary meshes. Only the arena builder supplies collision.
    internal sealed class HighlandLandscape
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colours = new List<Color32>();
        private readonly System.Random random = new System.Random(4237);

        internal void Build(Transform parent, Material material)
        {
            Ridge(141, 42, 18, 96);
            Ridge(88, 21, 10, 84);
            Save("HighlandRidges", parent, material);
            Meadow();
            Save("CourtyardGrass", parent, material);
        }

        private float Range(float low, float high)
        {
            return Mathf.Lerp(low, high, (float)random.NextDouble());
        }

        private static Vector3 Direction(float angle)
        {
            return new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
        }

        private void Ridge(float radius, float height, float variation, int segments)
        {
            const int rows = 5;
            var grid = new Vector3[rows, segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = 2 * Mathf.PI * i / segments;
                float peak = height + variation * (.64f * Mathf.Sin(angle * 7 + height)
                    + .37f * Mathf.Sin(angle * 15) + Range(-.45f, .45f));
                for (int j = 0; j < rows; j++)
                {
                    float t = j / (rows - 1f);
                    float distance = radius * (.62f + .38f * t) + Range(-5, 5);
                    float y = Mathf.Lerp(-7, peak, t) + Range(-3, 3);
                    grid[j, i] = Direction(angle + Range(-.026f, .026f)) * distance + Vector3.up * y;
                }
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                for (int j = 1; j < rows; j++)
                {
                    Vector3 a = grid[j-1, i];
                    Vector3 b = grid[j, i];
                    Vector3 c = grid[j, next];
                    Vector3 d = grid[j-1, next];
                    RockFace(a, b, c);
                    RockFace(a, c, d);
                }
            }
        }

        private void RockFace(Vector3 a, Vector3 b, Vector3 c)
        {
            float altitude = (a.y + b.y + c.y) / 3f;
            Color tint = Color.Lerp(new Color(.045f, .105f, .14f), new Color(.27f, .31f, .41f),
                Mathf.InverseLerp(2, 38, altitude));
            if (altitude > Range(31, 39)) tint = new Color(.82f, .86f, .91f);
            Triangle(a, b, c, tint * Range(.72f, 1.1f));
        }

        private void Meadow()
        {
            for (int i = 0; i < 1650; i++)
            {
                Vector3 centre = new Vector3(Range(-31,31), 0, Range(-31,31));
                float lane = Mathf.Min(Mathf.Abs(centre.x), Mathf.Abs(centre.z));
                if (lane < 3.35f || centre.sqrMagnitude < 79) continue;
                float scale = Range(.12f,.43f);
                Color tint = Color.Lerp(new Color(.10f,.18f,.04f), new Color(.62f,.55f,.11f), Range(0,1));
                for (int blade = 0; blade < 11; blade++)
                {
                    Vector3 root = centre + Direction(Range(0,6.28f)) * Range(0,.58f);
                    Vector3 width = Direction(Range(0,6.28f)) * .045f;
                    Vector3 tip = root + Vector3.up * scale * Range(.45f,1.35f)
                        + Direction(Range(0,6.28f)) * scale * .48f;
                    Triangle(root - width, tip, root + width, tint * Range(.6f,1.2f));
                }
            }
            // Windblown amber leaves near the inner trees and across the paths.
            for (int i = 0; i < 1650; i++)
            {
                Vector3 p = new Vector3(Range(-31,31), .023f, Range(-31,31));
                Vector3 along = Direction(Range(0, 6.28f)) * Range(.055f,.15f);
                Vector3 across = Vector3.Cross(along, Vector3.up) * .65f;
                Triangle(p - along, p + across, p + along, new Color(.85f,Range(.16f,.55f),.025f));
            }
        }

        private void Triangle(Vector3 a, Vector3 b, Vector3 c, Color colour)
        {
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            colours.Add(colour);
            colours.Add(colour);
            colours.Add(colour);
        }

        private void Save(string name, Transform parent, Material material)
        {
            string path = "Assets/_Project/Data/" + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            int[] indices = new int[vertices.Count];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            EditorUtility.SetDirty(mesh);
            var instance = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            instance.transform.SetParent(parent, false);
            instance.layer = LayerMask.NameToLayer("Environment");
            instance.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = instance.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            vertices.Clear();
            colours.Clear();
        }
    }
}
