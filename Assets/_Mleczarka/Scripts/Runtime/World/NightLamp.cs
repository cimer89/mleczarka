using System.Collections.Generic;
using UnityEngine;

namespace Mleczarka.World
{
    /// <summary>Miejsce światła nocnego (latarnia, lampa w domu). DayCycle przydziela tu najbliższe światła z puli.</summary>
    public class NightLamp : MonoBehaviour
    {
        public float range = 13f;
        /// <summary>Lampa w pomieszczeniu: świeci też w dzień, gdy gracz jest pod dachem.</summary>
        public bool indoor;
        public static readonly List<NightLamp> All = new List<NightLamp>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);
    }
}
