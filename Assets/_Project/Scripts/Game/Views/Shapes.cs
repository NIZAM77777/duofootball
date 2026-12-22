using System.Collections.Generic;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>Primitive and procedural mesh helpers. Nothing here has colliders: the sim owns all physics.</summary>
    public static class Shapes
    {
        private static readonly Mesh[] PrimitiveMeshes = new Mesh[6];
        private static readonly string[] PrimitiveFiles = { "New-Sphere.fbx", "New-Capsule.fbx", "New-Cylinder.fbx", "Cube.fbx", "New-Plane.fbx", "Quad.fbx" };

        /// <summary>
        /// Unity's built-in sphere, capsule, cylinder, cube, plane or quad mesh. Taken straight from the engine's
        /// resources rather than through GameObject.CreatePrimitive, which also adds a collider: the game never
        /// uses physics, and the web build strips the physics classes out altogether.
        /// </summary>
        public static Mesh PrimitiveMesh(PrimitiveType type)
        {
            int i = (int)type;
            if (PrimitiveMeshes[i] == null) PrimitiveMeshes[i] = Resources.GetBuiltinResource<Mesh>(PrimitiveFiles[i]);
            if (PrimitiveMeshes[i] == null)
            {
                // Should never happen; fall back to the slower way so nothing goes missing on screen.
                var temp = GameObject.CreatePrimitive(type);
                PrimitiveMeshes[i] = temp.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(temp);
            }
            return PrimitiveMeshes[i];
        }

        public static GameObject Primitive(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat, string name = null)
        {
            var go = new GameObject(name ?? type.ToString());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = PrimitiveMesh(type);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        public static GameObject Box(Transform parent, Vector3 center, Vector3 size, Material mat, string name = "Box") =>
            Primitive(PrimitiveType.Cube, parent, center, size, mat, name);

        /// <summary>A vertical cylinder from y0 to y1.</summary>
        public static GameObject Pole(Transform parent, Vector3 basePos, float radius, float height, Material mat, string name = "Pole") =>
            Primitive(PrimitiveType.Cylinder, parent, basePos + Vector3.up * height * 0.5f, new Vector3(radius * 2f, height * 0.5f, radius * 2f), mat, name);

        /// <summary>A cylinder between two points.</summary>
        public static GameObject Bar(Transform parent, Vector3 a, Vector3 b, float radius, Material mat, string name = "Bar")
        {
            var go = Primitive(PrimitiveType.Cylinder, parent, (a + b) * 0.5f, new Vector3(radius * 2f, (b - a).magnitude * 0.5f, radius * 2f), mat, name);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            return go;
        }

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, bool castShadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A flat quad on the XZ plane centred at the origin, facing up. UVs span (uvX, uvZ).</summary>
        public static Mesh FlatQuad(float sizeX, float sizeZ, float uvX = 1f, float uvZ = 1f)
        {
            float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
            var m = new Mesh { name = "FlatQuad" };
            m.vertices = new[] { new Vector3(-hx, 0, -hz), new Vector3(-hx, 0, hz), new Vector3(hx, 0, hz), new Vector3(hx, 0, -hz) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, uvZ), new Vector2(uvX, uvZ), new Vector2(uvX, 0) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A vertical quad in the XY plane (facing −Z), bottom-centre at the origin.</summary>
        public static Mesh WallQuad(float width, float height, float uvX = 1f, float uvY = 1f, bool doubleSided = true)
        {
            float hw = width * 0.5f;
            var m = new Mesh { name = "WallQuad" };
            var v = new List<Vector3> { new Vector3(-hw, 0, 0), new Vector3(-hw, height, 0), new Vector3(hw, height, 0), new Vector3(hw, 0, 0) };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(0, uvY), new Vector2(uvX, uvY), new Vector2(uvX, 0) };
            var t = new List<int> { 0, 1, 2, 0, 2, 3 };
            if (doubleSided)
            {
                v.AddRange(v.ToArray());
                uv.AddRange(uv.ToArray());
                t.AddRange(new[] { 4, 6, 5, 4, 7, 6 });
            }
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A flat ring (or arc) on the XZ plane.</summary>
        public static Mesh Ring(float radius, float width, float startDeg = 0f, float endDeg = 360f, int segments = 64)
        {
            var m = new Mesh { name = "Ring" };
            var v = new List<Vector3>();
            var t = new List<int>();
            float r0 = radius - width * 0.5f, r1 = radius + width * 0.5f;
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(startDeg, endDeg, i / (float)segments);
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * r0);
                v.Add(d * r1);
                if (i < segments)
                {
                    int k = i * 2;
                    t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
                }
            }
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            // Wind both ways so it shows whichever way the arc runs.
            var tris = m.triangles;
            var both = new int[tris.Length * 2];
            for (int i = 0; i < tris.Length; i += 3)
            {
                both[i] = tris[i]; both[i + 1] = tris[i + 1]; both[i + 2] = tris[i + 2];
                both[tris.Length + i] = tris[i]; both[tris.Length + i + 1] = tris[i + 2]; both[tris.Length + i + 2] = tris[i + 1];
            }
            m.triangles = both;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public static Mesh Disc(float radius, int segments = 32) => Ring(radius * 0.5f, radius, 0f, 360f, segments);
    }
}
