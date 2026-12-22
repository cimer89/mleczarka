using Mleczarka.Gameplay;
using UnityEngine;

namespace Mleczarka.ProductionFloor
{
    /// <summary>
    /// Kura na podwórku: drepcze, dziobie ziemię, przystaje i ucieka, gdy ktoś biegnie albo podchodzi za blisko.
    /// Ruch bez szkieletu: nogi, głowa i tułów to osobne części modelu obracane wokół swoich zawiasów. Daleko od gracza śpi (nie liczy się nic).
    /// </summary>
    public class Hen : MonoBehaviour
    {
        public float radius = 6f, walk = 0.45f, run = 2.6f;
        Transform _body, _head, _l, _r; Quaternion _qb, _qh, _ql, _qr; Vector3 _home, _target, _up, _side; float _until, _speed, _phase, _peck, _nextTurn, _far;
        GameController G => GameController.Instance;

        void Start()
        {
            foreach (var t in GetComponentsInChildren<Transform>()) { if (t.name.StartsWith("Tulow")) _body = t; else if (t.name.StartsWith("Glowa")) _head = t; else if (t.name.StartsWith("Noga_L")) _l = t; else if (t.name.StartsWith("Noga_P")) _r = t; }
            if (!_body || !_head || !_l || !_r) { enabled = false; return; }
            _qb = _body.localRotation; _qh = _head.localRotation; _ql = _l.localRotation; _qr = _r.localRotation; _home = _target = transform.position; _until = Time.time + Random.Range(0f, 5f); _phase = Random.value * 6f;
            _side = _body.parent.InverseTransformDirection(transform.right);
        }

        void Update()
        {
            if (!G || !G.player || Time.time < _far) return;
            var me = G.PlayerPosition; var away = transform.position - me; away.y = 0; float d = away.magnitude; if (d > 70f) { _far = Time.time + 1f + Random.value; return; }
            float want = 0f; bool scared = d < 1.6f || (d < 4f && (G.player.CurrentVehicle || G.player.OnBike || G.player.CurrentSpeed > 5.5f));
            if (scared) { _target = transform.position + away.normalized * 3f + Quaternion.Euler(0, 90, 0) * away.normalized * Mathf.Sin(_phase) * 1.2f; want = run; _until = Time.time + 1.2f; _peck = 0; }
            else
            {
                var to0 = _target - transform.position; to0.y = 0;
                if (to0.magnitude > 0.2f && Time.time < _until + 8f) want = (_home - transform.position).magnitude > radius * 1.6f ? run * 0.5f : walk;
                else if (Time.time > _until)
                {
                    if (Random.value < 0.6f) { _peck = 1.4f + Random.value * 1.6f; _until = Time.time + _peck + 0.4f; _target = transform.position; }
                    else { var c = Random.insideUnitCircle * radius; _target = _home + new Vector3(c.x, 0, c.y); _until = Time.time + Random.Range(1f, 4f); }
                }
            }
            var to = _target - transform.position; to.y = 0;
            if (want > 0 && Physics.Raycast(transform.position + Vector3.up * 0.25f, transform.forward, 0.45f, ~(1 << 2), QueryTriggerInteraction.Ignore) && Time.time > _nextTurn) { _target = transform.position + Quaternion.Euler(0, Random.value < 0.5f ? 110 : -110, 0) * transform.forward * 1.5f; _nextTurn = Time.time + 0.8f; }
            _speed = Mathf.MoveTowards(_speed, want, 6f * Time.deltaTime); if (to.sqrMagnitude > 0.01f && _speed > 0.05f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 420f * Time.deltaTime);
            if (_speed > 0.02f)
            {
                var p = transform.position + transform.forward * (_speed * Time.deltaTime); if (Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var h, 5f, ~(1 << 2), QueryTriggerInteraction.Ignore) && Mathf.Abs(h.point.y - transform.position.y) < 0.35f) p.y = h.point.y; transform.position = p;
            }
            // części: nogi na przemian, tułów lekko się kiwa, głowa „strzyka” w przód i dziobie
            _phase += Time.deltaTime * (4f + _speed * 11f); float leg = Mathf.Clamp01(_speed / walk) * (_speed > 1f ? 42f : 26f), s = Mathf.Sin(_phase);
            _l.localRotation = Quaternion.AngleAxis(s * leg, _side) * _ql; _r.localRotation = Quaternion.AngleAxis(-s * leg, _side) * _qr;
            float peck = 0f; if (_peck > 0) { _peck -= Time.deltaTime; peck = Mathf.Max(0f, Mathf.Sin(Time.time * 9f + _nextTurn)) * 1f; }
            _body.localRotation = Quaternion.AngleAxis(peck * 26f + Mathf.Sin(_phase * 2f) * leg * 0.06f, _side) * _qb; _head.localRotation = Quaternion.AngleAxis(peck * 88f - (_peck > 0 ? -18f : Mathf.Sin(_phase * 2f) * leg * 0.45f), _side) * _qh;
        }
    }
}
