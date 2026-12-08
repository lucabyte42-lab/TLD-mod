// The sled's burner warms whoever rides it or stands near it, while it is lit. Only warmth: nothing to cook on.
// The warmth is the game's own heat source (base game, no DLC), the same kind of thing a stove or a fire carries; it is
// part of the sled and the game does not save it.
using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace SlittaDiLuca
{
    public static class Galley
    {
        public static float Heat = 12f;        // degrees given at the sled
        public static float Inner = 1.5f;      // full warmth within this distance (the rider is inside it)
        public static float Outer = 6f;        // no warmth beyond this one

        static GameObject _holder;
        static HeatSource _heat;
        static bool _on, _registered;
        static string _info = "non costruita";
        static MelonLogger.Instance _log;

        /// <summary>Called while the sled is being built. The cooking spots of the model are no longer used.</summary>
        public static void Build(Transform root, List<Vector3> spots, Vector3 burner, MelonLogger.Instance log)
        {
            _log = log;
            _holder = null; _heat = null; _on = false; _registered = false;
            try
            {
                _holder = new GameObject("calore della slitta");
                _holder.transform.SetParent(root, false);
                _holder.transform.localPosition = burner;
                _heat = _holder.AddComponent<HeatSource>();
                _heat.m_MaxTempIncrease = Heat;
                _heat.m_MaxTempIncreaseInnerRadius = Inner;
                _heat.m_MaxTempIncreaseOuterRadius = Outer;
                _heat.m_TimeToReachMaxTempMinutes = 0.5f;
                _heat.m_StartOn = false;
                _info = "calore pronto";
            }
            catch (Exception e)
            {
                _info = "errore: " + e.Message;
                _log?.Error("slitta, calore: " + e);
            }
        }

        static void Register()
        {
            if (_registered || _heat == null) return;
            _registered = true;
            try { GameManager.GetHeatSourceManagerComponent().AddHeatSource(_heat); }
            catch (Exception e) { _log?.Warning("slitta, calore (registrazione): " + e.Message); }
        }

        /// <summary>Every frame: the warmth follows the burner of the sled.</summary>
        public static void Set(bool lit)
        {
            if (_heat == null) return;
            try
            {
                if (lit)
                {
                    Register();
                    if (!_on || !_heat.IsTurnedOn())
                    {
                        _heat.m_MaxTempIncrease = Heat;
                        _heat.m_MaxTempIncreaseInnerRadius = Inner;
                        _heat.m_MaxTempIncreaseOuterRadius = Outer;
                        _heat.TurnOn();
                    }
                    _on = true;
                }
                else if (_on)
                {
                    _on = false;
                    _heat.TurnOff();
                }
            }
            catch (Exception e) { _log?.Warning("slitta, calore: " + e.Message); }
        }

        /// <summary>Nothing can be cooked on the sled any more, so nothing keeps it from leaving.</summary>
        public static bool Busy() => false;

        public static Dictionary<string, object> Status()
        {
            var d = new Dictionary<string, object> { ["info"] = _info, ["heat"] = Heat, ["inner"] = Inner, ["outer"] = Outer, ["on"] = _on };
            try
            {
                if (_heat != null) { d["heat_on"] = _heat.IsTurnedOn(); d["heat_now"] = Math.Round(_heat.GetCurrentTempIncrease(), 1); }
            }
            catch (Exception e) { d["error"] = e.Message; }
            return d;
        }
    }
}
