using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MFR.Game
{
    /// <summary>
    /// Draws the crowd with GPU instancing (one draw per shirt colour) and makes it bounce: a gentle idle sway,
    /// a cheer on chances, and a jumping wave after a goal.
    /// </summary>
    public sealed class CrowdAnimator : MonoBehaviour
    {
        private struct Fan
        {
            public Vector3 Pos;
            public Quaternion Rot;
            public float Phase;
            public float Height;
            public int Skin;
        }

        private static readonly Color[] Shirts =
        {
            Palette.Blue, Palette.Red, Color.white, Palette.Gold, new Color(0.3f, 0.85f, 0.45f), new Color(0.2f, 0.22f, 0.3f),
        };

        private readonly List<Fan>[] _groups = new List<Fan>[Shirts.Length];
        private Matrix4x4[][] _matrices;
        private Material[] _materials;
        private Mesh _bodyMesh;
        private RenderParams[] _params;
        // Heads: one more instanced draw per skin tone, so the stands read as people rather than pegs.
        private readonly int[] _headCount = new int[Palette.Skin.Length];
        private readonly int[] _headNext = new int[Palette.Skin.Length];
        private Matrix4x4[][] _heads;
        private RenderParams[] _headParams;
        private Mesh _headMesh;
        private float _excitement;
        private float _waveTime = -10f;
        private float _waveDir = 1f;

        public int Count { get; private set; }

        private void Awake() => EnsureGroups();

        private void EnsureGroups()
        {
            for (int i = 0; i < _groups.Length; i++)
                if (_groups[i] == null) _groups[i] = new List<Fan>();
        }

        public void Add(Vector3 pos, Quaternion rot, int seed, float random01)
        {
            EnsureGroups();
            int g = Mathf.Abs(seed) % Shirts.Length;
            int skin = Mathf.Abs(seed / 7) % Palette.Skin.Length;
            _groups[g].Add(new Fan { Pos = pos, Rot = rot, Phase = random01 * Mathf.PI * 2f, Height = 0.85f + random01 * 0.25f, Skin = skin });
            _headCount[skin]++;
            Count++;
        }

        public void Finish()
        {
            _bodyMesh = Shapes.PrimitiveMesh(PrimitiveType.Capsule);
            _matrices = new Matrix4x4[_groups.Length][];
            _materials = new Material[_groups.Length];
            _params = new RenderParams[_groups.Length];
            for (int g = 0; g < _groups.Length; g++)
            {
                _matrices[g] = new Matrix4x4[_groups[g].Count];
                _materials[g] = Mat.Instanced(Shirts[g]);
                _params[g] = new RenderParams(_materials[g]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
            }
            _headMesh = Shapes.PrimitiveMesh(PrimitiveType.Sphere);
            _heads = new Matrix4x4[_headCount.Length][];
            _headParams = new RenderParams[_headCount.Length];
            for (int k = 0; k < _headCount.Length; k++)
            {
                _heads[k] = new Matrix4x4[_headCount[k]];
                _headParams[k] = new RenderParams(Mat.Instanced(Palette.Skin[k])) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
            }
        }

        /// <summary>0..1: how loud and bouncy the crowd is right now.</summary>
        public void Excite(float level) => _excitement = Mathf.Max(_excitement, Mathf.Clamp01(level));

        /// <summary>A goal: everyone jumps, in a wave running along the stands.</summary>
        public void GoalWave(bool towardPositiveX)
        {
            _excitement = 1f;
            _waveTime = Time.time;
            _waveDir = towardPositiveX ? 1f : -1f;
        }

        public float Excitement => _excitement;

        private void Update()
        {
            if (_matrices == null) return;
            float t = Time.time;
            _excitement = Mathf.MoveTowards(_excitement, 0.12f, Time.deltaTime * 0.18f);
            float waveAge = t - _waveTime;
            for (int k = 0; k < _headNext.Length; k++) _headNext[k] = 0;
            for (int g = 0; g < _groups.Length; g++)
            {
                var list = _groups[g];
                var mats = _matrices[g];
                for (int i = 0; i < list.Count; i++)
                {
                    var f = list[i];
                    float bob = Mathf.Abs(Mathf.Sin(t * (2.5f + _excitement * 6f) + f.Phase)) * (0.03f + _excitement * 0.35f);
                    if (waveAge < 4f)
                    {
                        float arrive = (f.Pos.x * _waveDir + 30f) / 30f;
                        float local = waveAge - arrive * 0.8f;
                        if (local > 0f && local < 0.6f) bob += Mathf.Sin(local / 0.6f * Mathf.PI) * 0.6f;
                    }
                    mats[i] = Matrix4x4.TRS(f.Pos + Vector3.up * bob, f.Rot, new Vector3(0.42f, f.Height * 0.5f, 0.36f));
                    _heads[f.Skin][_headNext[f.Skin]++] = Matrix4x4.TRS(f.Pos + Vector3.up * (bob + f.Height * 0.5f + 0.1f), f.Rot, new Vector3(0.3f, 0.32f, 0.3f));
                }
                if (mats.Length > 0) Graphics.RenderMeshInstanced(_params[g], _bodyMesh, 0, mats);
            }
            for (int k = 0; k < _heads.Length; k++)
                if (_heads[k].Length > 0) Graphics.RenderMeshInstanced(_headParams[k], _headMesh, 0, _heads[k]);
        }
    }
}
