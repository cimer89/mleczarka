using UnityEngine;

namespace Mleczarka.Player
{
    /// <summary>
    /// Noszenie: przedmiot jest przypięty do tułowia (rusza się z biodrami, nie z wymachem rąk), a dłonie po animacji sięgają do przedmiotu.
    /// Skrzynka — obie dłonie po bokach, przed brzuchem; mały towar — prawa dłoń przed sobą, lewa ręka swobodna.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CarryRig : MonoBehaviour
    {
        Animator _a; Transform _root, _hips; int _layer = -1; float _wBox, _wItem, _hipY; int _boxFrame = -9, _itemFrame = -9; Vector3 _box, _item; bool _init;
        Transform _uaL, _laL, _haL, _uaR, _laR, _haR;

        public static CarryRig For(FarmerController f)
        {
            var a = f ? f.GetComponentInChildren<Animator>() : null; if (!a || !a.isHuman) return null;
            var c = a.GetComponent<CarryRig>(); if (!c) c = a.gameObject.AddComponent<CarryRig>(); c.Init(a, f.transform); return c;
        }

        void Init(Animator a, Transform root)
        {
            if (_init) return; _init = true; _a = a; _root = root; _hips = a.GetBoneTransform(HumanBodyBones.Hips); _hipY = 0.92f;
            _layer = a.runtimeAnimatorController ? a.GetLayerIndex("Noszenie") : -1;
            _uaL = a.GetBoneTransform(HumanBodyBones.LeftUpperArm); _laL = a.GetBoneTransform(HumanBodyBones.LeftLowerArm); _haL = a.GetBoneTransform(HumanBodyBones.LeftHand);
            _uaR = a.GetBoneTransform(HumanBodyBones.RightUpperArm); _laR = a.GetBoneTransform(HumanBodyBones.RightLowerArm); _haR = a.GetBoneTransform(HumanBodyBones.RightHand);
        }

        /// <summary>Wywoływane co klatkę, gdy postać niesie skrzynkę o połowie wymiarów e. Zwraca środek skrzynki (świat).</summary>
        public Vector3 Box(Vector3 e) { _box = e; _boxFrame = Time.frameCount; return BoxCenter; }
        /// <summary>Wywoływane co klatkę, gdy postać trzyma mały towar o połowie wymiarów e. Zwraca środek towaru (świat).</summary>
        public Vector3 Item(Vector3 e) { _item = e; _itemFrame = Time.frameCount; return ItemCenter; }

        Vector3 At(float x, float y, float z) { float hy = _hips ? _hips.position.y - _root.position.y : _hipY; return _root.position + Vector3.up * (Mathf.Lerp(_hipY, hy, 0.6f) + y) + _root.right * x + _root.forward * z; }
        Vector3 BoxCenter => At(0, 0.20f, 0.17f + _box.z);
        Vector3 ItemCenter => At(0.17f, 0.20f, 0.36f);

        void LateUpdate()
        {
            if (!_init) return; int f = Time.frameCount; bool act = _a.GetComponent<ActionAnim>() is ActionAnim x && x && (x.IKActive || x.Current != ActionAnim.Kind.None);
            _wBox = Mathf.MoveTowards(_wBox, f - _boxFrame <= 1 ? 1 : 0, Time.deltaTime * 5f);
            _wItem = Mathf.MoveTowards(_wItem, f - _itemFrame <= 1 && !act ? 1 : 0, Time.deltaTime * 5f);
            if (_layer > 0) _a.SetLayerWeight(_layer, _wBox);
            Vector3 fw = _root.forward, r = _root.right, up = Vector3.up;
            if (_wBox > 0)
            {
                var c = BoxCenter; float w = Mathf.SmoothStep(0, 1, _wBox);
                for (int s = -1; s <= 1; s += 2)
                {
                    var fing = (fw * 0.93f + up * 0.12f - r * s * 0.1f).normalized; var back = (r * s - up * 0.25f).normalized;
                    var wrist = c + r * s * (_box.x + 0.03f) - up * (_box.y * 0.45f) - fw * 0.10f;
                    var pole = (s < 0 ? _uaL : _uaR).position - up * 0.6f + r * s * 0.35f - fw * 0.25f;
                    if (s < 0) Limb.Solve(_uaL, _laL, _haL, wrist, Limb.Hand(false, fing, back), pole, w); else Limb.Solve(_uaR, _laR, _haR, wrist, Limb.Hand(true, fing, back), pole, w);
                }
            }
            else if (_wItem > 0)
            {
                var c = ItemCenter; float w = Mathf.SmoothStep(0, 1, _wItem);
                // dłoń otwarta w górę pod spodem towaru, przedramię w poziomie przy boku
                var fing = (fw * 0.95f - r * 0.28f).normalized; var wrist = c - up * (_item.y + 0.035f) - fing * 0.085f;
                Limb.Solve(_uaR, _laR, _haR, wrist, Limb.Hand(true, fing, -up), _uaR.position - up * 0.6f + r * 0.2f - fw * 0.4f, w);
            }
        }
    }
}
