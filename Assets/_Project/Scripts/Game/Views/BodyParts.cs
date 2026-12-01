using System.Collections.Generic;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Footballer body-part meshes. Uses the Blender-made library (Resources/Characters/FootballerParts, generated
    /// by Tools/blender/make_footballer_parts.py) when it exists; otherwise falls back to Unity primitives so the
    /// game always runs.
    /// </summary>
    public static class BodyParts
    {
        private static Dictionary<string, Mesh> _meshes;
        private static readonly Dictionary<string, PrimitiveType> Fallback = new Dictionary<string, PrimitiveType>
        {
            { "Torso", PrimitiveType.Capsule }, { "Shorts", PrimitiveType.Cube }, { "Limb", PrimitiveType.Capsule },
            { "Boot", PrimitiveType.Cube }, { "Head", PrimitiveType.Sphere }, { "HairCrop", PrimitiveType.Sphere },
            { "HairSpikes", PrimitiveType.Sphere },
        };

        private static void Load()
        {
            _meshes = new Dictionary<string, Mesh>();
            var lib = Resources.Load<GameObject>("Characters/FootballerParts");
            if (lib == null) return;
            foreach (var mf in lib.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && Fallback.ContainsKey(mf.gameObject.name))
                    _meshes[mf.gameObject.name] = Normalize(mf.sharedMesh, Fallback[mf.gameObject.name] == PrimitiveType.Capsule ? 2f : 1f);
        }

        /// <summary>Re-centres a mesh and scales it so its largest side matches the primitive it replaces.</summary>
        private static Mesh Normalize(Mesh src, float targetMax)
        {
            var b = src.bounds;
            float max = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (max < 1e-5f) return src;
            float k = targetMax / max;
            var verts = src.vertices;
            for (int i = 0; i < verts.Length; i++) verts[i] = (verts[i] - b.center) * k;
            var m = new Mesh { name = src.name + "_unit" };
            m.indexFormat = src.indexFormat;
            m.subMeshCount = src.subMeshCount;
            m.vertices = verts;
            m.normals = src.normals;
            m.uv = src.uv;
            for (int s = 0; s < src.subMeshCount; s++) m.SetTriangles(src.GetTriangles(s), s);
            m.RecalculateBounds();
            return m;
        }

        public static bool HasLibrary
        {
            get
            {
                if (_meshes == null) Load();
                return _meshes.Count > 0;
            }
        }

        /// <summary>Creates a body part. Library meshes are authored at unit size, so the same scale fits both.</summary>
        public static GameObject Part(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            if (_meshes == null) Load();
            if (_meshes.TryGetValue(name, out var mesh))
            {
                var go = Shapes.MeshObject(name, parent, mesh, mat, true);
                go.transform.localPosition = localPos;
                go.transform.localScale = scale;
                return go;
            }
            var type = Fallback.TryGetValue(name, out var t) ? t : PrimitiveType.Cube;
            return Shapes.Primitive(type, parent, localPos, scale, mat, name);
        }
    }
}
