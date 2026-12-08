// The grapple is taken in hand from the backpack: on the prybar's page the game's own "use" button appears. Pressed, with a
// mountaineering rope in the backpack, it closes the backpack, ties the rope to the middle of the prybar and puts the
// grapple in the player's hands. Nothing is built: any prybar and any rope will do.

using System;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace SlittaDiLuca
{
    public static class GrapplePanel
    {
        public static string Info = "mai vista";
        static bool _shown;                          // the page is showing a prybar
        static float _used;

        static bool IsHook(GearItem gi) { return Grapple.IsPrybar(gi); }

        public static void Buttons(ItemDescriptionPage page, GearItem gi)
        {
            _shown = IsHook(gi);
            if (!_shown) return;
            bool rope = Grapple.HasRope();
            try
            {
                if (page.m_MouseButtonEquip != null) page.m_MouseButtonEquip.SetActive(true);
                if (page.m_Label_MouseButtonEquip != null) page.m_Label_MouseButtonEquip.text = Grapple.InHand ? Lang.T("Riponi", "Put away") : Lang.T("Usa", "Use");
                var b = page.m_UIButton_ButtonEquip;
                if (b != null) { b.gameObject.SetActive(true); b.isEnabled = rope || Grapple.InHand; }
                Info = "pulsante usa mostrato, corda " + rope + ", pulsante " + (b != null ? b.name : "nessuno") + ", oggetto " + (page.m_MouseButtonEquip != null ? page.m_MouseButtonEquip.name : "nessuno");
            }
            catch (Exception e) { Info = "errore: " + e.Message; }
        }

        /// <summary>The use button was pressed: true if it was ours to handle.</summary>
        public static bool Use(GearItem gi)
        {
            if (!IsHook(gi)) return false;
            if (Time.unscaledTime - _used < 0.4f) return true;
            _used = Time.unscaledTime;
            if (Grapple.InHand) { Grapple.Hold(false); Close(); return true; }
            if (!Grapple.HasRope()) { Grapple.Say(Lang.T("Per il rampino ti serve anche una corda da alpinismo nello zaino.", "For the grapple you also need a mountaineering rope in your backpack.")); return true; }
            Close();
            Grapple.Hold(true);
            return true;
        }

        static void Close()
        {
            try
            {
                var p = InterfaceManager.GetPanel<Panel_Inventory>();
                if (p != null) p.Enable(false);
            }
            catch (Exception e) { Info = "chiusura dello zaino: " + e.Message; }
        }

        public static bool Shown => _shown;
    }

    [HarmonyPatch(typeof(ItemDescriptionPage), nameof(ItemDescriptionPage.UpdateButtons))]
    static class GrapplePage_UpdateButtons
    {
        static void Postfix(ItemDescriptionPage __instance, GearItem gi)
        {
            try { GrapplePanel.Buttons(__instance, gi); } catch { }
        }
    }

    [HarmonyPatch(typeof(Panel_Inventory), nameof(Panel_Inventory.OnEquip))]
    static class GrapplePanel_OnEquip
    {
        static bool Prefix(Panel_Inventory __instance)
        {
            try
            {
                var it = __instance.GetCurrentlySelectedItem();
                var gi = it == null ? null : it.m_GearItem;
                if (GrapplePanel.Use(gi)) return false;
            }
            catch (Exception e) { GrapplePanel.Info = "usa: " + e.Message; }
            return true;
        }
    }
}
