using System.Collections;
using Mleczarka.Core;
using Mleczarka.Gameplay;
using Mleczarka.Player;
using UnityEngine;

namespace Mleczarka.ProductionFloor
{
    /// <summary>Łóżko w domu gracza: F — sen do 6:00 (wieczorem i w nocy) albo dwugodzinna drzemka w dzień. Czas biegnie w symulacji, gra się zapisuje.</summary>
    public class PlayerBed : MonoBehaviour
    {
        public Transform bedside, pillow; public float reach = 1.9f;
        float _black; bool _sleeping; GUIStyle _big; string _caption = "";
        GameController G => GameController.Instance;
        public bool Sleeping => _sleeping;

        void Start() { GameController.HintHook += Hint; GameController.ActionHook += Action; }
        void OnDestroy() { GameController.HintHook -= Hint; GameController.ActionHook -= Action; }

        bool Near()
        {
            if (_sleeping || !G || !G.player || G.player.CurrentVehicle || G.player.OnBike) return false;
            var d = G.player.transform.position - bedside.position; if (Mathf.Abs(d.y) > 1.5f) return false; d.y = 0; return d.magnitude < reach;
        }

        string Hint() => _sleeping ? "" : !Near() ? null : LifeSim.NightSleep(G.Sim.S) ? "F — połóż się spać (do 6:00)" : "F — zdrzemnij się (2 godziny)";
        Result? Action() { if (!Near()) return null; StartCoroutine(Sleep()); return Result.Success(""); }

        IEnumerator Sleep()
        {
            _sleeping = true; var pl = G.player; bool night = LifeSim.NightSleep(G.Sim.S); double left = LifeSim.SleepSeconds(G.Sim.S);
            pl.orbitWhenBlocked = false; pl.InputBlocked = true;
            _caption = night ? "Dobranoc…" : "Drzemka…";
            for (float t = 0; t < 0.7f; t += Time.deltaTime) { _black = t / 0.7f; yield return null; }
            _black = 1f;
            // czas biegnie na raty, żeby gra nie zamarła na klatkę
            while (left > 0) { double part = System.Math.Min(20, left); G.SkipTime(part); left -= part; yield return null; }
            if (night) G.Sim.S.life.nights++;
            G.SaveGame();
            var cc = pl.GetComponent<CharacterController>(); if (cc) cc.enabled = false; pl.transform.SetPositionAndRotation(bedside.position + Vector3.up * 0.05f, bedside.rotation); if (cc) cc.enabled = true;
            var c = G.Sim.Clock(); _caption = $"Dzień {c.day}, {c.text}"; yield return new WaitForSeconds(0.9f);
            for (float t = 0; t < 0.9f; t += Time.deltaTime) { _black = 1f - t / 0.9f; yield return null; }
            _black = 0; pl.InputBlocked = false; pl.orbitWhenBlocked = true; _sleeping = false;
            var p = G.Sim.S.players[GameController.Me];
            G.Say(CareerSim.Active(p) ? $"{(night ? "Wyspany" : "Wypoczęty")}. Od własnych krów czeka {CareerSim.L(p.career.cowMilk)} l mleka." : $"Jest {c.text}. Gra zapisana.");
        }

        void OnGUI()
        {
            if (_black <= 0) return; GUI.depth = -100;
            var o = GUI.color; GUI.color = new Color(0.02f, 0.03f, 0.06f, _black); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (_big == null) _big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _big.fontSize = Mathf.RoundToInt(Screen.height * 0.045f); GUI.color = new Color(1f, 0.93f, 0.78f, _black); GUI.Label(new Rect(0, 0, Screen.width, Screen.height), _caption, _big); GUI.color = o;
        }
    }
}
