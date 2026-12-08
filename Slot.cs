// Everything this mod remembers belongs to one save: UserData\SlittaDiLuca\salvataggi\<save>\<what>.txt.
// A new game starts with nothing: no sled, no dog, no grapple, recipes not yet found.
using System;
using System.IO;
using System.Text.RegularExpressions;
using Il2Cpp;

namespace SlittaDiLuca
{
    public static class Slot
    {
        /// <summary>The save being played ("" in the main menu).</summary>
        public static string Name { get; private set; } = "";

        static string Root => Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "SlittaDiLuca", "salvataggi");

        /// <summary>The file where this save keeps one kind of state; null when no save is loaded.</summary>
        public static string File(string what)
        {
            if (string.IsNullOrEmpty(Name)) return null;
            string dir = Path.Combine(Root, Regex.Replace(Name, "[^A-Za-z0-9_.-]", "_"));
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, what + ".txt");
        }

        /// <summary>True once each time a different save is loaded (or the game goes back to the menu).</summary>
        public static bool Changed()
        {
            string now = "";
            try { now = SaveGameSystem.GetCurrentSaveName() ?? ""; } catch { }
            if (now == Name) return false;
            Name = now;
            return true;
        }
    }
}
