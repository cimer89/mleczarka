using Mleczarka.Gameplay;
using UnityEngine;

namespace Mleczarka.World
{
    /// <summary>Ognisko: migotanie światła i trzask ognia w pobliżu gracza; w ulewie przygasa.</summary>
    public class Campfire : MonoBehaviour
    {
        public Light glow; float _base;
        void Start() { if (glow) _base = glow.intensity; }
        void Update()
        {
            var d = DayCycle.Instance; float k = d ? Mathf.Lerp(0.5f, 1.5f, d.Night) * (1f - 0.7f * d.Rain) : 1f;
            if (glow) glow.intensity = _base * k * (0.82f + 0.18f * Mathf.PerlinNoise(Time.time * 7f, 0.3f) + 0.12f * Mathf.Sin(Time.time * 13f));
            var g = GameController.Instance; if (!g) return; float dist = Vector3.Distance(g.PlayerPosition, transform.position);
            GameAudio.Loop("Ognisko", dist < 28f, transform, 0.9f);
        }
    }
}
