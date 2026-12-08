// What the player reads follows the language of the game: Italian when the game is in Italian, English otherwise.
using System;
using System.Globalization;
using Il2Cpp;

namespace SlittaDiLuca
{
    public static class Lang
    {
        static bool? _it;
        static float _at = -100f;

        /// <summary>True when the game is set to Italian (checked again every few seconds: the language can change in the options).</summary>
        public static bool It
        {
            get
            {
                float now = UnityEngine.Time.unscaledTime;
                if (_it == null || now - _at > 5f)
                {
                    _at = now;
                    try { _it = (Localization.Language ?? "").StartsWith("Ital", StringComparison.OrdinalIgnoreCase); }
                    catch { _it ??= false; }
                }
                return _it.Value;
            }
        }

        /// <summary>The Italian text or the English one.</summary>
        public static string T(string it, string en) => It ? it : en;

        /// <summary>A number the way the language writes it: 1,5 in Italian, 1.5 in English.</summary>
        public static string N(float v, string format = "0.0")
        {
            var s = v.ToString(format, CultureInfo.InvariantCulture);
            return It ? s.Replace('.', ',') : s;
        }
    }
}
