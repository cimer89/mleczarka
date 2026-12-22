using UnityEngine;

namespace Mleczarka.World
{
    /// <summary>Powolny obrót wokół osi modelu (śmigła wiatraka).</summary>
    public class Spinner : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward; public float degreesPerSecond = 22f;
        void Update() => transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
