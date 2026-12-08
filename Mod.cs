// Slitta di Luca - the sled, the mechanical dog, the owl, the grapple and the explosive arrow, for a game without shortcuts.
// Nothing changes the game from outside: no menus, no keys, no backpack editing. What is here is found and built in the game:
//   - Luca's notebook, in the helicopter workshop of the Forsaken Airfield, teaches two recipes (Taccuino, Progetti);
//   - the sled is built outdoors in ten hours, the explosive arrows anywhere;
//   - the grapple is a prybar and a mountaineering rope from the backpack ("Use" on the prybar, GrapplePanel);
//   - the dog and the owl come when called with a whistle made from a spent casing (Whistle), from the first day.
// Everything the mod remembers belongs to the save being played (Slot).
using System;
using MelonLoader;
using Il2Cpp;

[assembly: MelonInfo(typeof(SlittaDiLuca.Mod), "SlittaDiLuca", "1.0.0", "Luca")]
[assembly: MelonGame("Hinterland", "TheLongDark")]

namespace SlittaDiLuca
{
    public class Mod : MelonMod
    {
        public const string Version = "1.0.0";

        public override void OnInitializeMelon()
        {
            Sled.Init(LoggerInstance);
            Dog.Init(LoggerInstance);
            Grapple.Init(LoggerInstance);
            Owl.Init(LoggerInstance);
            Whistle.Init(LoggerInstance);
            Progetti.Init(LoggerInstance);
            Taccuino.Init(LoggerInstance);
            LoggerInstance.Msg("Luca's Sled " + Version + ": the notebook is in the helicopter workshop of the Forsaken Airfield.");
        }

        // The game can stay hung on its way out (seen once: frozen on "waiting for the async thread to finish", nothing being
        // written, the window still on screen). When the game says it is quitting, a watch starts: if the process is still
        // there after a while, it is ended, so the player is never left with a frozen window.
        public override void OnApplicationQuit()
        {
            try
            {
                var t = new System.Threading.Thread(() =>
                {
                    System.Threading.Thread.Sleep(12000);
                    try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { }
                }) { IsBackground = true, Name = "SlittaDiLuca exit" };
                t.Start();
            }
            catch { }
        }

        public override void OnUpdate()
        {
            if (Slot.Changed()) Reload();
            bool inGame = InGame();
            try { if (inGame) Progetti.Ensure(); } catch (Exception e) { LoggerInstance.Warning("recipes: " + e.Message); }
            try { Taccuino.OnUpdate(inGame); } catch (Exception e) { LoggerInstance.Warning("notebook: " + e.Message); }
            try { Sled.OnUpdate(inGame); }
            catch (Exception e) { Sled.Dismount(null); LoggerInstance.Error("sled: " + e); }
            try { Grapple.OnUpdate(inGame); } catch (Exception e) { LoggerInstance.Warning("grapple: " + e.Message); }
            try { Dog.OnUpdate(inGame); }
            catch (Exception e) { LoggerInstance.Error("dog: " + e); }
            try { BoomArrow.OnUpdate(inGame); } catch (Exception e) { LoggerInstance.Warning("explosive arrow: " + e.Message); }
            try { Whistle.OnUpdate(inGame); } catch (Exception e) { LoggerInstance.Warning("whistle: " + e.Message); }
            try { Owl.OnUpdate(inGame); }
            catch (Exception e) { Owl.End(null); LoggerInstance.Error("owl: " + e); }
        }

        // another save (or back to the menu): every piece forgets the last one and reads this one's state
        void Reload()
        {
            LoggerInstance.Msg("save: " + (Slot.Name.Length > 0 ? Slot.Name : "(menu)"));
            try { Owl.End(null); } catch { }
            try { Taccuino.Reload(); } catch (Exception e) { LoggerInstance.Warning("notebook: " + e.Message); }
            try { Progetti.Reload(); } catch (Exception e) { LoggerInstance.Warning("recipes: " + e.Message); }
            try { Sled.Reload(); } catch (Exception e) { LoggerInstance.Warning("sled: " + e.Message); }
            try { Dog.LoadSave(); } catch (Exception e) { LoggerInstance.Warning("dog: " + e.Message); }
            try { Grapple.Reload(); } catch (Exception e) { LoggerInstance.Warning("grapple: " + e.Message); }
            try { BoomArrow.Reload(); } catch (Exception e) { LoggerInstance.Warning("explosive arrow: " + e.Message); }
        }

        public override void OnLateUpdate()
        {
            bool inGame = InGame();
            try { Sled.OnLateUpdate(inGame); }
            catch (Exception e) { Sled.Dismount(null); LoggerInstance.Error("sled: " + e); }
            try { Owl.OnLateUpdate(); } catch { }
        }

        public override void OnGUI()
        {
            try { Taccuino.OnGUI(); } catch { }
        }

        static bool InGame()
        {
            try
            {
                if (GameManager.IsMainMenuActive()) return false;
                var scene = GameManager.m_ActiveScene;
                if (string.IsNullOrEmpty(scene) || scene == "MainMenu" || scene == "Boot" || scene == "Empty") return false;
                return GameManager.GetPlayerManagerComponent() != null && GameManager.GetInventoryComponent() != null;
            }
            catch { return false; }
        }
    }
}
