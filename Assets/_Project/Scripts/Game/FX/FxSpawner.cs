using UnityEngine;

namespace MFR.Game
{
    /// <summary>Particle effects made in code: kick dust, tackle flash and goal confetti.</summary>
    public sealed class FxSpawner : MonoBehaviour
    {
        private ParticleSystem _dust, _flash, _confetti;

        public static FxSpawner Create(Transform parent)
        {
            var go = new GameObject("FX");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<FxSpawner>();
            fx._dust = fx.MakeSystem("Dust", Mat.Particles(false), 0.45f, 0.5f, 2.5f, new Color(0.9f, 0.95f, 0.8f, 0.6f), 0.4f, 0.1f);
            fx._flash = fx.MakeSystem("Flash", Mat.Particles(true), 0.25f, 0.9f, 7f, new Color(1f, 0.95f, 0.6f, 1f), 0f, 0f);
            fx._confetti = fx.MakeSystem("Confetti", Mat.Particles(false), 2.6f, 0.22f, 9f, Color.white, 1.2f, 0.8f);
            var main = fx._confetti.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 12f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rot = fx._confetti.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            fx._confetti.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var shape = fx._confetti.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 1.5f;
            return fx;
        }

        private ParticleSystem MakeSystem(string name, Material mat, float life, float size, float speed, Color color, float gravity, float drag)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.2f;
            var limit = ps.limitVelocityOverLifetime;
            if (drag > 0f) { limit.enabled = true; limit.drag = drag; limit.limit = 100f; }
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            mat.mainTexture = Textures.SoftTexture();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        private static void Burst(ParticleSystem ps, Vector3 pos, int count, Color? color = null)
        {
            var p = new ParticleSystem.EmitParams { position = pos, applyShapeToPosition = true };
            if (color.HasValue) p.startColor = color.Value;
            ps.Emit(p, count);
        }

        public void KickDust(Vector3 pos, float power) => Burst(_dust, pos + Vector3.up * 0.05f, Mathf.RoundToInt(Mathf.Lerp(5, 14, power)));

        public void TackleFlash(Vector3 pos)
        {
            Burst(_flash, pos + Vector3.up * 0.6f, 14);
            Burst(_dust, pos, 10);
        }

        public void Confetti(Vector3 pos, Color team)
        {
            var colors = new[] { team, Color.white, Palette.Gold, team * 0.8f };
            for (int i = 0; i < colors.Length; i++)
            {
                var c = colors[i];
                c.a = 1f;
                var p = new ParticleSystem.EmitParams { position = pos, applyShapeToPosition = true, startColor = c };
                _confetti.Emit(p, 45);
            }
        }
    }
}
