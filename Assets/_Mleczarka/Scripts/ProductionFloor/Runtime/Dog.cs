using Mleczarka.Core;
using Mleczarka.Gameplay;
using Mleczarka.Player;
using UnityEngine;

namespace Mleczarka.ProductionFloor
{
    /// <summary>Pies Burek: pilnuje domu, biegnie przywitać gracza, chodzi za nim po obejściu i daje się pogłaskać (F).</summary>
    public class Dog : MonoBehaviour
    {
        public RuntimeAnimatorController controller; public float homeRadius = 34f, walk = 1.5f, run = 5.2f;
        Vector3 _home, _target; float _until, _speed, _happy; Animator _a;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        GameController G => GameController.Instance;

        void Start()
        {
            _home = _target = transform.position; _a = GetComponentInChildren<Animator>(); if (_a && controller) { _a.runtimeAnimatorController = controller; _a.applyRootMotion = false; }
            GameController.HintHook += Hint; GameController.ActionHook += Action;
        }
        void OnDestroy() { GameController.HintHook -= Hint; GameController.ActionHook -= Action; }
        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        void Update()
        {
            if (!G || !G.player) return; var me = G.PlayerPosition; float dMe = Flat(me - transform.position), want = 0f;
            bool follow = Flat(me - _home) < homeRadius && !G.player.CurrentVehicle;
            if (Time.time < _happy) want = 0f;
            else if (follow) { if (dMe > 2.6f) { _target = me; want = dMe > 6f ? run : walk * 1.4f; } }
            else
            {
                if (Flat(_target - transform.position) < 0.7f && Time.time > _until) { var r = Random.insideUnitCircle * 7f; _target = _home + new Vector3(r.x, 0, r.y); _until = Time.time + Random.Range(5f, 14f); }
                if (Time.time > _until - 4f || Flat(_target - _home) > 9f) want = Flat(_target - transform.position) > 0.7f ? (Flat(transform.position - _home) > 14f ? run : walk) : 0f;
            }
            var to = _target - transform.position; to.y = 0;
            if (want > 0 && Physics.SphereCast(transform.position + Vector3.up * 0.4f, 0.16f, transform.forward, out var hit, 0.7f, ~(1 << 2), QueryTriggerInteraction.Ignore) && hit.normal.y < 0.5f && !hit.collider.GetComponentInParent<FarmerController>())
            { to = Vector3.Cross(Vector3.up, hit.normal); if (Vector3.Dot(to, _target - transform.position) < 0) to = -to; want = Mathf.Min(want, walk); }   // omija przeszkodę bokiem
            _speed = Mathf.MoveTowards(_speed, want, 7f * Time.deltaTime);
            var face = _speed > 0.1f ? to : (dMe < 5f ? me - transform.position : Vector3.zero); face.y = 0;
            if (face.sqrMagnitude > 0.02f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 260f * Time.deltaTime);
            var p = transform.position + transform.forward * (_speed * Time.deltaTime);
            if (Physics.Raycast(p + Vector3.up * 0.7f, Vector3.down, out var g, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                if (g.point.y - transform.position.y > 0.32f) p = transform.position;   // nie wskakuje na meble i płoty
                else p.y = Mathf.MoveTowards(transform.position.y, g.point.y, 5f * Time.deltaTime);
            }
            transform.position = p; if (_a) _a.SetFloat(SpeedId, _speed);
        }

        bool Near() => G && G.player && !G.player.CurrentVehicle && !G.player.OnBike && Flat(G.player.transform.position - transform.position) < 1.7f;
        string Hint() => Near() && Time.time > _happy ? "F — pogłaszcz Burka" : null;
        Result? Action()
        {
            if (!Near() || Time.time < _happy) return null; _happy = Time.time + 2.5f;
            var pl = G.player.transform; var to = transform.position - pl.position; to.y = 0; if (to.sqrMagnitude > 0.01f) pl.rotation = Quaternion.LookRotation(to);
            G.Act(ActionAnim.Kind.Bierze, 1.4f); return Result.Success("Burek merda ogonem.");
        }
    }
}
