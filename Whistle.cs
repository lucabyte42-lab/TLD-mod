// A spent casing is a whistle: you blow across its mouth. On the page of a casing in the backpack the game's own button
// appears as "Fischia". A rifle casing is the dog's: one long note calls it when it is away, three short ones send it off
// when it is with you. A revolver casing, two short notes, calls the owl; the owl is not sent away with the whistle.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace SlittaDiLuca
{
    public static class Whistle
    {
        public const string RifleCasing = "GEAR_RifleAmmoCasing", RevolverCasing = "GEAR_RevolverAmmoCasing";
        // The game has no whistle and its sounds are silenced by rules of their own, so the whistle is made here: the note
        // of air blown across a closed tube, written as a .wav in UserData and played by Windows itself, outside the game's
        // sound engine. A rifle casing is the longer tube, so the lower note; the revolver's is higher.
        // A file "fischio-cane-mio.wav" or "fischio-gufo-mio.wav" in UserData is played instead, if there.
        public static string Sound = "";                 // a sound of the game instead of ours, if ever wanted
        public static float Long = 0.9f, Short = 0.28f, Gap = 0.18f, OwlDelay = 3f;
        public static float DogHz = 1750f, OwlHz = 2900f, Volume = 0.6f, Breath = 0.22f;
        static bool _made;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool PlaySound(string pszSound, IntPtr hmod, uint fdwSound);
        const uint SND_ASYNC = 0x0001, SND_NODEFAULT = 0x0002, SND_FILENAME = 0x00020000;

        static string FileOf(int kind, bool mine) =>
            Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, (kind == 1 ? "fischio-cane" : kind == 3 ? "fischio-cane-via" : "fischio-gufo") + (mine ? "-mio" : "") + ".wav");

        // how long the whole whistle lasts
        static float Lasts(int kind) => kind == 1 ? Long : kind == 3 ? Short * 3f + Gap * 2f : Short * 2f + Gap;

        // one blown note into the buffer: a soft start that slides up to the pitch, a little waver, breath noise, a soft end
        static void Blown(float[] buf, int rate, float at, float len, float hz, System.Random rnd)
        {
            int i0 = (int)(at * rate), n = (int)(len * rate);
            double ph = 0, ph3 = 0; float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n && i0 + i < buf.Length; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Clamp01(t / 0.045f) * Mathf.Clamp01((len - t) / 0.07f);
                env = env * env * (3f - 2f * env);
                float f = hz * (1f - 0.06f * Mathf.Exp(-t / 0.03f)) * (1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 5.5f * t));
                ph += 2.0 * Math.PI * f / rate; ph3 += 2.0 * Math.PI * f * 3.0 / rate;
                float white = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.35f; lp2 += (lp - lp2) * 0.05f;            // the hiss of the breath, without its rumble
                float tone = (float)Math.Sin(ph) + 0.10f * (float)Math.Sin(ph3);
                tone *= 1f + 0.5f * (lp - lp2);                                   // the air makes the note unsteady
                buf[i0 + i] += env * (tone * (1f - Breath) + (lp - lp2) * Breath * 2.2f);
            }
        }

        static void Make(int kind)
        {
            const int rate = 44100;
            float total = Lasts(kind) + 0.06f;
            var buf = new float[(int)(total * rate)];
            var rnd = new System.Random(kind * 7919);
            if (kind == 1) Blown(buf, rate, 0f, Long, DogHz, rnd);
            else if (kind == 3) { for (int i = 0; i < 3; i++) Blown(buf, rate, i * (Short + Gap), Short, DogHz * (1f + 0.015f * i), rnd); }
            else { Blown(buf, rate, 0f, Short, OwlHz, rnd); Blown(buf, rate, Short + Gap, Short, OwlHz * 1.02f, rnd); }
            using (var fs = new FileStream(FileOf(kind, false), FileMode.Create, FileAccess.Write, FileShare.Read))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = buf.Length * 2;
                w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' }); w.Write(36 + bytes);
                w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' }); w.Write(bytes);
                for (int i = 0; i < buf.Length; i++) w.Write((short)(Mathf.Clamp(buf[i] * Volume, -1f, 1f) * 32000f));
            }
        }

        /// <summary>Write the two notes again (after a change of pitch, length or volume).</summary>
        public static void Remake() { _made = false; }

        // our own note, whole: true if Windows took it
        static bool PlayOurs(int kind)
        {
            try
            {
                if (!_made) { Make(1); Make(2); Make(3); _made = true; }
                string f = File.Exists(FileOf(kind, true)) ? FileOf(kind, true) : FileOf(kind, false);
                bool ok = PlaySound(f, IntPtr.Zero, SND_ASYNC | SND_NODEFAULT | SND_FILENAME);
                SoundInfo = Path.GetFileName(f) + (ok ? " ok" : " (Windows non lo suona)");
                return ok;
            }
            catch (Exception e) { SoundInfo = "fischio nostro: " + e.Message; _log?.Warning("fischietto, suono: " + e); return false; }
        }
        public static string Info = "mai usato", SoundInfo = "mai suonato";

        static MelonLogger.Instance _log;
        static float _used;
        static int _kind;                    // 0 nothing going on, 1 dog come, 2 owl, 3 dog away
        static int _step;
        static float _t;
        static uint _snd;

        public static void Init(MelonLogger.Instance log) { _log = log; }

        static int Kind(GearItem gi)
        {
            if (gi == null || gi.name == null) return 0;
            if (gi.name.StartsWith(RifleCasing)) return 1;
            if (gi.name.StartsWith(RevolverCasing)) return 2;
            return 0;
        }

        static void Say(string msg)
        {
            try { HUDMessage.AddMessage(msg, false, false); } catch { }
            _log?.Msg(msg);
        }

        public static void Buttons(ItemDescriptionPage page, GearItem gi)
        {
            if (Kind(gi) == 0) return;
            try
            {
                if (page.m_MouseButtonEquip != null) page.m_MouseButtonEquip.SetActive(true);
                if (page.m_Label_MouseButtonEquip != null) page.m_Label_MouseButtonEquip.text = Lang.T("Fischia", "Whistle");
                var b = page.m_UIButton_ButtonEquip;
                if (b != null) { b.gameObject.SetActive(true); b.isEnabled = true; }
                Info = "pulsante mostrato su " + gi.name;
            }
            catch (Exception e) { Info = "errore: " + e.Message; }
        }

        /// <summary>The button was pressed: true if the item was a casing and the whistle took it.</summary>
        public static bool Use(GearItem gi)
        {
            int k = Kind(gi);
            if (k == 0) return false;
            if (Time.unscaledTime - _used < 0.4f) return true;
            _used = Time.unscaledTime;
            try { var p = InterfaceManager.GetPanel<Panel_Inventory>(); if (p != null) p.Enable(false); } catch (Exception e) { Info = "chiusura dello zaino: " + e.Message; }
            Blow(k == 1 && Dog.Enabled ? 3 : k);        // the dog's casing: come if it is away, go if it is here
            return true;
        }

        /// <summary>Blow the whistle: 1 the dog's long note (come), 2 the owl's two notes, 3 the dog's three short notes (go).</summary>
        public static string Blow(int kind)
        {
            if (kind < 1 || kind > 3) return "fischio sconosciuto";
            if (_kind != 0) return "stai già fischiando";
            _kind = kind; _step = 0; _t = 0.25f;              // a breath first, while the backpack closes
            Info = kind == 1 ? "fischio lungo: il cane" : kind == 3 ? "tre fischi brevi: il cane va via" : "due fischi brevi: il gufo";
            return "ok";
        }

        static void Note(bool on)
        {
            try
            {
                if (_snd != 0) { try { GameAudioManager.StopPlayingID(ref _snd, 70); } catch { } _snd = 0; }
                if (!on || string.IsNullOrEmpty(Sound)) return;
                var pl = GameManager.GetPlayerObject();
                if (pl == null) return;
                _snd = GameAudioManager.PlaySound(Sound, pl);
                SoundInfo = Sound + (_snd != 0 ? " ok" : " (non parte)");
            }
            catch (Exception e) { SoundInfo = Sound + ": " + e.Message; }
        }

        public static void OnUpdate(bool inGame)
        {
            if (_kind == 0) return;
            if (!inGame) { Note(false); _kind = 0; return; }
            if (Time.timeScale < 0.01f) return;
            _t -= Time.unscaledDeltaTime;
            if (_t > 0f) return;
            // dog: breath, long note, end.   owl: breath, short note, gap, short note, end.
            if (string.IsNullOrEmpty(Sound))
            {
                if (_step == 0) { PlayOurs(_kind); _t = Lasts(_kind); _step = 1; return; }
                Arrive(_kind);
            }
            else if (_kind == 3)
            {
                if (_step == 0 || _step == 2 || _step == 4) { Note(true); _t = Short; _step++; return; }
                if (_step == 1 || _step == 3) { Note(false); _t = Gap; _step++; return; }
                Note(false); Arrive(3);
            }
            else if (_kind == 1)
            {
                if (_step == 0) { Note(true); _t = Long; _step = 1; return; }
                Note(false); Arrive(1);
            }
            else
            {
                if (_step == 0 || _step == 2) { Note(true); _t = Short; _step++; return; }
                if (_step == 1) { Note(false); _t = Gap; _step = 2; return; }
                Note(false); Arrive(2);
            }
            _kind = 0;
        }

        static void Arrive(int kind)
        {
            try
            {
                if (kind == 1)
                {
                    if (Dog.Enabled) Say(Dog.Who + Lang.T(" è già con te.", " is already with you."));
                    else Dog.Show(true);
                }
                else if (kind == 3)
                {
                    if (Dog.Enabled) Dog.Show(false);
                }
                else
                {
                    if (Owl.Flying) return;
                    if (Owl.Pending) Say(Lang.T("Il gufo sta già arrivando.", "The owl is already on its way."));
                    else if (Owl.Here) Say(Lang.T("Il gufo è già qui.", "The owl is already here."));
                    else
                    {
                        string r = Owl.Call(OwlDelay);
                        Say(r == "ok" ? Lang.T("Il gufo ti ha sentito.", "The owl heard you.") : Lang.T("Gufo: ", "Owl: ") + r);
                    }
                }
            }
            catch (Exception e) { _log?.Warning("fischietto: " + e); }
        }

        public static Dictionary<string, object> Status() => new Dictionary<string, object>
        {
            ["info"] = Info, ["sound"] = Sound, ["played"] = SoundInfo, ["dog_hz"] = DogHz, ["owl_hz"] = OwlHz, ["volume"] = Volume, ["breath"] = Breath, ["long"] = Long, ["short"] = Short, ["gap"] = Gap, ["owl_delay"] = OwlDelay, ["blowing"] = _kind,
        };
    }

    [HarmonyPatch(typeof(ItemDescriptionPage), nameof(ItemDescriptionPage.UpdateButtons))]
    static class WhistlePage_UpdateButtons
    {
        static void Postfix(ItemDescriptionPage __instance, GearItem gi)
        {
            try { Whistle.Buttons(__instance, gi); } catch { }
        }
    }

    [HarmonyPatch(typeof(Panel_Inventory), nameof(Panel_Inventory.OnEquip))]
    static class WhistlePanel_OnEquip
    {
        static bool Prefix(Panel_Inventory __instance)
        {
            try
            {
                var it = __instance.GetCurrentlySelectedItem();
                var gi = it == null ? null : it.m_GearItem;
                if (Whistle.Use(gi)) return false;
            }
            catch (Exception e) { Whistle.Info = "fischia: " + e.Message; }
            return true;
        }
    }
}
