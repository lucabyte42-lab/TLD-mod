// The two recipes of Luca's notebook: the sled and the explosive arrow. They are recipes of the game itself, made
// with its own user blueprint loader (BlueprintManager.LoadUserBlueprint), crafted in its own crafting window, with its own
// materials, tools, time and light. They stay out of the list until the notebook has been read in this save.
//
// A recipe of the game must give an object of the game. So:
//   sled     gives one scrap metal, taken away at once: the sled itself is this mod's, and it is put in the world.
//            Only outdoors, never at a workbench, and only if this save has no sled yet.
// The grapple is no recipe: a prybar and a mountaineering rope in the backpack, "Use" on the prybar (GrapplePanel).
//   arrow    gives a simple arrow, and one explosive charge is counted for it (BoomArrow.AddCharges).
using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Il2Cpp;
using Il2CppTLD.Gear;
using Il2CppTLD.IntBackedUnit;
using MelonLoader;
using UnityEngine;

namespace SlittaDiLuca
{
    public static class Progetti
    {
        public const string SledToken = "GEAR_ScrapMetal";      // what the sled recipe gives the game, removed at once

        public class Recipe
        {
            public string Key, TitleIt, TitleEn, DescIt, DescEn, Icon, Json;
            public string Title => Lang.T(TitleIt, TitleEn);
            public string Desc => Lang.T(DescIt, DescEn);
            public float PowderKg;      // gunpowder the recipe also asks for, in kg (0: none)
            public BlueprintData Bp;
            public bool Failed;
        }

        // Base game objects only: no DLC needed.
        public static readonly Recipe Sled = new Recipe
        {
            Key = "slitta", TitleIt = "Slitta di Luca", TitleEn = "Luca's Sled", Icon = "slitta.png",
            DescIt = "Una slitta da guidare in piedi, spinta da un piccolo motore Stirling che brucia olio per lanterne. "
                   + "Si costruisce solo all'aperto: non passa dalla porta di nessun laboratorio. Dieci ore di lavoro.",
            DescEn = "A sled you ride standing, pushed by a small Stirling engine that burns lantern fuel. "
                   + "It can only be built outdoors: it would not fit through any workshop door. Ten hours of work.",
            Json = @"{
  ""RequiredGear"": [
    { ""Item"": ""GEAR_ReclaimedWoodB"", ""Count"": 10 },
    { ""Item"": ""GEAR_ScrapMetal"", ""Count"": 12 },
    { ""Item"": ""GEAR_Rope"", ""Count"": 1 },
    { ""Item"": ""GEAR_KeroseneLampB"", ""Count"": 1 },
    { ""Item"": ""GEAR_JerrycanRusty"", ""Count"": 1 },
    { ""Item"": ""GEAR_LeatherDried"", ""Count"": 2 }
  ],
  ""RequiredPowders"": [], ""RequiredLiquids"": [],
  ""RequiredTool"": ""GEAR_SimpleTools"",
  ""OptionalTools"": [ ""GEAR_HighQualityTools"" ],
  ""CraftedResult"": ""GEAR_ScrapMetal"", ""CraftedResultCount"": 1,
  ""DurationMinutes"": 600,
  ""RequiresLight"": true, ""Locked"": false, ""IgnoreLockInSurvival"": true,
  ""AppearsInStoryOnly"": false, ""AppearsInSurvivalOnly"": false,
  ""AppliedSkill"": ""None"", ""ImprovedSkill"": ""None"",
  ""RequiredCraftingLocation"": ""Anywhere"",
  ""RequiresLitFire"": false, ""CanIncreaseRepairSkill"": false, ""UsesPhoto"": false
}",
        };

        public static readonly Recipe Arrow = new Recipe
        {
            Key = "freccia", TitleIt = "Freccia esplosiva", TitleEn = "Explosive Arrow", Icon = "freccia.png", PowderKg = 0.025f,
            DescIt = "Svuota il bengala, mettici 25 g di polvere da sparo e rimetti la testa del bengala; legalo con il panno sotto la punta "
                   + "di una freccia semplice. Quando la freccia cade, la testa del bengala fa da innesco e scoppia: "
                   + "ogni animale vicino muore, la freccia non si recupera.",
            DescEn = "Empty the flare, fill it with 25 g of gunpowder and put the head of the flare back on; tie it with the cloth under "
                   + "the point of a simple arrow. When the arrow comes down, the head of the flare is the primer and it goes off: "
                   + "every animal nearby dies, and the arrow is gone.",
            Json = @"{
  ""RequiredGear"": [
    { ""Item"": ""GEAR_Arrow"", ""Count"": 1 },
    { ""Item"": ""GEAR_FlareA"", ""Count"": 1 },
    { ""Item"": ""GEAR_Cloth"", ""Count"": 1 }
  ],
  ""RequiredPowders"": [], ""RequiredLiquids"": [],
  ""RequiredTool"": """", ""OptionalTools"": [],
  ""CraftedResult"": ""GEAR_Arrow"", ""CraftedResultCount"": 1,
  ""DurationMinutes"": 20,
  ""RequiresLight"": true, ""Locked"": false, ""IgnoreLockInSurvival"": true,
  ""AppearsInStoryOnly"": false, ""AppearsInSurvivalOnly"": false,
  ""AppliedSkill"": ""None"", ""ImprovedSkill"": ""None"",
  ""RequiredCraftingLocation"": ""Anywhere"",
  ""RequiresLitFire"": false, ""CanIncreaseRepairSkill"": false, ""UsesPhoto"": false
}",
        };

        public static readonly Recipe[] All = { Sled, Arrow };

        /// <summary>The notebook was read in this save: the recipes are known.</summary>
        public static bool Known { get; private set; }

        static MelonLogger.Instance _log;
        static float _checkAt;

        public static void Init(MelonLogger.Instance log) { _log = log; }

        static string KnownFile => Slot.File("taccuino");

        public static void Reload()
        {
            Known = false;
            try { var f = KnownFile; Known = f != null && File.Exists(f); } catch { }
        }

        /// <summary>The notebook was read: the two recipes appear in the crafting window from now on.</summary>
        public static void Learn()
        {
            if (Known) return;
            Known = true;
            try { var f = KnownFile; if (f != null) File.WriteAllText(f, "letto"); } catch { }
            Say(Lang.T("Hai imparato dal taccuino di Luca: Slitta di Luca e Freccia esplosiva.", "From Luca's notebook you learned: Luca's Sled and Explosive Arrow."));
        }

        static void Say(string msg)
        {
            try { HUDMessage.AddMessage(msg, false, false); } catch { }
            _log?.Msg(msg);
        }

        public static Recipe Of(BlueprintData bp)
        {
            if (bp == null) return null;
            foreach (var r in All) if (r.Bp != null && r.Bp.Pointer == bp.Pointer) return r;
            return null;
        }

        // ------------------------------------------------------------ registration
        /// <summary>Make sure the game has the two recipes; it may build its list again (new game, loading), so this is
        /// checked every few seconds and after the game loads its own user blueprints.</summary>
        public static void Ensure(bool now = false)
        {
            if (!now && Time.unscaledTime - _checkAt < 3f) return;
            _checkAt = Time.unscaledTime;
            BlueprintManager bm = null;
            try { bm = BlueprintManager.Instance; } catch { }
            if (bm == null) return;
            foreach (var r in All)
            {
                try
                {
                    if (r.Failed) continue;
                    if (r.Bp != null && Listed(bm, r.Bp)) continue;
                    r.Bp = null;
                    int before = bm.m_UserBlueprints == null ? 0 : bm.m_UserBlueprints.Count;
                    bool ok = bm.LoadUserBlueprint(r.Json);
                    int after = bm.m_UserBlueprints == null ? 0 : bm.m_UserBlueprints.Count;
                    if (!ok || after <= before)
                    {
                        r.Failed = true;      // not tried again every few seconds: the log says why once
                        _log?.Error("ricetta " + r.Title + ": il gioco non l'ha accettata (LoadUserBlueprint " + ok + ", " + before + " -> " + after + ")");
                        continue;
                    }
                    r.Bp = bm.m_UserBlueprints[after - 1];
                    try { r.Bp.name = "SlittaDiLuca_" + r.Key; } catch { }
                    Mend(bm, r);
                    if (r.PowderKg > 0f) AddPowder(bm, r);
                    if (!Listed(bm, r.Bp)) bm.m_AllBlueprints.Add(r.Bp);
                    _log?.Msg("ricetta registrata: " + r.Title);
                    Describe(r);
                }
                catch (Exception e) { r.Failed = true; _log?.Error("ricetta " + r.Title + ": " + e); }
            }
        }

        /// <summary>A recipe read from text leaves some of its lists empty (null) where the game's own recipes always have one,
        /// and the crafting window stops at the first null it meets while it filters its list (no recipes, no categories).
        /// Every list or array that is null gets an empty one; the sound of the work is taken from one of the game's recipes.
        /// What was filled, and what is still null here but not in a game recipe, goes to the log.</summary>
        static void Mend(BlueprintManager bm, Recipe r)
        {
            var b = r.Bp;
            BlueprintData model = null;
            try
            {
                var all = bm.m_AllBlueprints;
                for (int i = 0; all != null && i < all.Count && model == null; i++)
                {
                    var x = all[i];
                    if (x == null || Of(x) != null) continue;
                    try { if (x.m_CraftedResultGear != null && x.m_CraftingAudio != null) model = x; } catch { }
                }
            }
            catch { }
            var filled = new List<string>();
            var still = new List<string>();
            foreach (var pr in typeof(BlueprintData).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                try
                {
                    if (!pr.Name.StartsWith("m_") || !pr.CanRead || !pr.CanWrite || pr.PropertyType.IsValueType || pr.PropertyType == typeof(string)) continue;
                    if (pr.GetValue(b) != null) continue;
                    var t = pr.PropertyType;
                    object v = null;
                    if (t.IsGenericType && t.Name.StartsWith("List")) v = Activator.CreateInstance(t);
                    else if (t.Name.StartsWith("Il2CppReferenceArray") || t.Name.StartsWith("Il2CppStructArray")) v = Activator.CreateInstance(t, 0L);
                    else if (pr.Name == "m_CraftingAudio" && model != null) v = pr.GetValue(model);
                    if (v != null) { pr.SetValue(b, v); filled.Add(pr.Name); }
                    else if (model != null && pr.GetValue(model) != null) still.Add(pr.Name);
                }
                catch (Exception e) { still.Add(pr.Name + " (" + e.GetType().Name + ")"); }
            }
            try { b.InitializeOptionalTools(); } catch (Exception e) { still.Add("attrezzi facoltativi: " + e.Message); }
            _log?.Msg("ricetta " + r.Title + ": riempiti " + (filled.Count == 0 ? "nessuno" : string.Join(", ", filled))
                      + "; ancora vuoti (pieni nelle ricette del gioco) " + (still.Count == 0 ? "nessuno" : string.Join(", ", still)) + (model != null ? ", modello " + model.name : ""));
        }

        /// <summary>For the log: what the game made of a recipe (result, place, lock), to see why a window may leave it out.</summary>
        public static void Describe(Recipe r)
        {
            try
            {
                var b = r.Bp;
                string res = "?"; try { res = b.m_CraftedResultGear != null ? b.m_CraftedResultGear.name : "nessuno"; } catch { }
                string tool = "?"; try { tool = b.m_RequiredTool != null ? b.m_RequiredTool.name : "nessuno"; } catch { }
                string lk = "?"; try { lk = b.Locked + "/" + b.m_Locked + ", IsLocked " + b.IsLocked(false) + "/" + b.IsLocked(true); } catch (Exception e) { lk = e.Message; }
                string dis = "?"; try { dis = b.ShouldDisableForCurrentMode().ToString(); } catch (Exception e) { dis = e.Message; }
                _log?.Msg("  " + r.Title + ": risultato " + res + ", luogo " + b.m_RequiredCraftingLocation + ", attrezzo " + tool + ", bloccata " + lk + ", disattivata per la modalità " + dis
                          + ", materiali " + (b.m_RequiredGear == null ? 0 : b.m_RequiredGear.Length) + ", tipo " + b.m_CraftingResultType);
            }
            catch (Exception e) { _log?.Warning("descrizione ricetta " + r.Title + ": " + e.Message); }
        }

        /// <summary>Adds gunpowder to a recipe: the kind of powder is taken from one of the game's own recipes that uses it
        /// (the rifle cartridge asks for 10 g), so the game weighs, checks and spends it as it does for its own.</summary>
        static void AddPowder(BlueprintManager bm, Recipe r)
        {
            try
            {
                PowderType powder = null;
                var all = bm.m_AllBlueprints;
                for (int i = 0; all != null && i < all.Count; i++)
                {
                    var b = all[i];
                    if (b == null || b.m_RequiredPowder == null) continue;
                    for (int j = 0; j < b.m_RequiredPowder.Length; j++)
                    {
                        var p = b.m_RequiredPowder[j].m_Powder;
                        if (p == null) continue;
                        if (powder == null || p.name == "POWDER_Gunpowder") powder = p;
                    }
                    if (powder != null && powder.name == "POWDER_Gunpowder") break;
                }
                if (powder == null) { _log?.Warning("ricetta " + r.Title + ": polvere da sparo non trovata, la ricetta resta senza"); return; }
                var need = new BlueprintData.RequiredPowder();
                need.m_Powder = powder;
                need.m_Quantity = ItemWeight.FromKilograms(r.PowderKg);
                var old = r.Bp.m_RequiredPowder;
                int n = old == null ? 0 : old.Length;
                var list = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<BlueprintData.RequiredPowder>(n + 1);
                for (int k = 0; k < n; k++) list[k] = old[k];
                list[n] = need;
                r.Bp.m_RequiredPowder = list;
                _log?.Msg("ricetta " + r.Title + ": " + (r.PowderKg * 1000f).ToString("0") + " g di " + powder.name);
            }
            catch (Exception e) { _log?.Warning("ricetta " + r.Title + ", polvere: " + e.Message); }
        }

        static bool Listed(BlueprintManager bm, BlueprintData bp)
        {
            var all = bm.m_AllBlueprints;
            if (all == null) return false;
            for (int i = 0; i < all.Count; i++) if (all[i] != null && all[i].Pointer == bp.Pointer) return true;
            return false;
        }

        // ------------------------------------------------------------ rules
        public static bool Visible(BlueprintData bp)
        {
            var r = Of(bp);
            return r == null || Known;
        }

        static bool Indoors()
        {
            try { return GameManager.GetWeatherComponent().IsIndoorEnvironment(); } catch { return false; }
        }

        /// <summary>Why this recipe cannot be started here, or null.</summary>
        public static string Refusal(Recipe r, CraftingLocation where)
        {
            if (r == null) return null;
            if (!Known) return Lang.T("Non conosci ancora questo progetto.", "You do not know this blueprint yet.");
            if (r == Sled)
            {
                if (SlittaDiLuca.Sled.Exists) return Lang.T("Hai già la tua Slitta di Luca.", "You already have your sled.");
                if (where == CraftingLocation.Workbench || where == CraftingLocation.FurnitureWorkbench || where == CraftingLocation.AmmoWorkbench || where == CraftingLocation.Forge)
                    return Lang.T("La slitta non si costruisce al banco da lavoro: serve spazio all'aperto.", "The sled is not built at a workbench: it needs room outdoors.");
                if (Indoors()) return Lang.T("La slitta si costruisce solo all'aperto.", "The sled can only be built outdoors.");
            }
            return null;
        }

        // ------------------------------------------------------------ what was there before the work started
        static int _arrowsBefore = -1;
        static readonly Dictionary<int, float> _fuelBefore = new Dictionary<int, float>();   // lantern fuel in each container, by instance
        static Recipe _working;

        public static void Started(Recipe r)
        {
            _working = r;
            _arrowsBefore = -1;
            _fuelBefore.Clear();
            try
            {
                if (r == Sled)          // the jerry can and the lantern go into the sled: so does the fuel in them
                    foreach (var gi in Items("GEAR_"))
                    {
                        float l = SlittaDiLuca.Sled.FuelIn(gi);
                        if (l > 0.0005f) _fuelBefore[gi.m_InstanceID] = l;
                    }
                if (r == Arrow) _arrowsBefore = BoomArrow.ArrowsInBackpack();
            }
            catch (Exception e) { _log?.Warning("inizio lavoro: " + e.Message); }
        }

        static List<GearItem> Items(string prefab)
        {
            var o = new List<GearItem>();
            var list = GameManager.GetInventoryComponent().m_Items;
            for (int i = 0; i < list.Count; i++)
            {
                var gi = list[i] == null ? null : list[i].m_GearItem;
                if (gi != null && gi.name != null && gi.name.StartsWith(prefab)) o.Add(gi);
            }
            return o;
        }

        /// <summary>The game finished a piece of work: if it was one of the notebook's, do what the recipe really makes.</summary>
        public static void Finished(BlueprintData bp)
        {
            var r = Of(bp) ?? _working;
            if (r == null || (bp != null && Of(bp) == null)) return;
            _working = null;
            try
            {
                if (r == Sled)
                {
                    TakeToken();
                    // the containers the work used up are gone from the backpack: their fuel is in the sled's tank now
                    var still = new HashSet<int>();
                    foreach (var gi in Items("GEAR_")) still.Add(gi.m_InstanceID);
                    float fuel = 0f;
                    foreach (var kv in _fuelBefore) if (!still.Contains(kv.Key)) fuel += kv.Value;
                    _fuelBefore.Clear();
                    SlittaDiLuca.Sled.Built(fuel);
                }
                else if (r == Arrow)
                {
                    int n = _arrowsBefore >= 0 ? BoomArrow.ArrowsInBackpack() - _arrowsBefore : 0;
                    // the game took one arrow for each one it gave back: count from the recipe when the difference says nothing
                    if (n <= 0) n = 1;
                    BoomArrow.AddCharges(n);
                    Say(n == 1 ? Lang.T("Una freccia esplosiva pronta.", "One explosive arrow ready.") : n + Lang.T(" frecce esplosive pronte.", " explosive arrows ready."));
                }
            }
            catch (Exception e) { _log?.Error("fine lavoro " + r.Title + ": " + e); }
        }

        // the sled recipe gave the game one scrap metal: it goes, the sled is what was made
        static void TakeToken()
        {
            foreach (var gi in Items(SledToken))
            {
                try
                {
                    var st = gi.m_StackableItem;
                    if (st != null && st.m_Units > 1) st.m_Units -= 1;
                    else GameManager.GetInventoryComponent().DestroyGear(gi.gameObject);
                }
                catch (Exception e) { _log?.Warning("slitta costruita, ferraglia segnaposto: " + e.Message); }
                return;
            }
        }

        // ------------------------------------------------------------ how the recipes look
        static readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();

        public static Texture2D Icon(Recipe r)
        {
            if (r == null || string.IsNullOrEmpty(r.Icon)) return null;
            if (_icons.TryGetValue(r.Icon, out var t)) return t;
            t = null;
            try
            {
                string f = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "SlittaDiLuca", "icone", r.Icon);
                if (File.Exists(f))
                {
                    t = new Texture2D(2, 2);
                    ImageConversion.LoadImage(t, File.ReadAllBytes(f));
                    t.name = "SlittaDiLuca_" + r.Key;
                    UnityEngine.Object.DontDestroyOnLoad(t);
                }
            }
            catch (Exception e) { _log?.Warning("icona " + r.Icon + ": " + e.Message); t = null; }
            _icons[r.Icon] = t;
            return t;
        }
    }

    // ---------------------------------------------------------------- the game's crafting window
    [HarmonyPatch(typeof(BlueprintManager), nameof(BlueprintManager.LoadAllUserBlueprints))]
    static class Progetti_Load { static void Postfix() { try { Progetti.Ensure(true); } catch { } } }

    // not yet read in this save: the recipes are not in the list at all
    [HarmonyPatch(typeof(Panel_Crafting), nameof(Panel_Crafting.ItemPassesFilter))]
    static class Progetti_Filter
    {
        static void Postfix(BlueprintData bpi, ref bool __result) { try { if (__result && !Progetti.Visible(bpi)) __result = false; } catch { } }
    }

    // greyed out where it cannot be made (the sled indoors, at a workbench, or when this save already has one)
    [HarmonyPatch(typeof(Panel_Crafting), nameof(Panel_Crafting.CanCraftBlueprint))]
    static class Progetti_CanCraft
    {
        static void Postfix(Panel_Crafting __instance, BlueprintData bpi, ref bool __result)
        {
            try
            {
                if (!__result) return;
                var r = Progetti.Of(bpi);
                if (r != null && Progetti.Refusal(r, __instance.GetCurrentCraftingLocation()) != null) __result = false;
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(Panel_Crafting), nameof(Panel_Crafting.OnBeginCrafting))]
    static class Progetti_Begin
    {
        static bool Prefix(Panel_Crafting __instance)
        {
            try
            {
                var r = Progetti.Of(__instance.SelectedBPI);
                if (r == null) return true;
                string no = Progetti.Refusal(r, __instance.GetCurrentCraftingLocation());
                if (no != null)
                {
                    try { HUDMessage.AddMessage(no, false, false); } catch { }
                    return false;
                }
                Progetti.Started(r);
            }
            catch { }
            return true;
        }
    }

    [HarmonyPatch(typeof(Panel_Crafting), nameof(Panel_Crafting.OnCraftingSuccess))]
    static class Progetti_Success
    {
        static void Postfix(Panel_Crafting __instance)
        {
            BlueprintData bp = null;
            try { bp = __instance.SelectedBPI; } catch { }
            try { Progetti.Finished(bp); } catch { }
        }
    }

    // the name, description and picture of the notebook's recipes instead of those of the object the game hands over
    [HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.GetDisplayedNameWithCount))]
    static class Progetti_Name
    {
        static void Postfix(BlueprintData __instance, ref string __result)
        {
            try { var r = Progetti.Of(__instance); if (r != null) __result = r.Title; } catch { }
        }
    }

    // the game looks the icon up among its own pictures (m_CraftingIcon), and a recipe read from text has none: it would stop
    // with an error before a postfix could run. So for the notebook's recipes the game's lookup is not run at all.
    [HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.GetCraftingIcon))]
    static class Progetti_Icon
    {
        static bool Prefix(BlueprintData __instance, ref Texture2D __result)
        {
            try
            {
                var r = Progetti.Of(__instance);
                if (r == null) return true;
                __result = Progetti.Icon(r);
                return false;
            }
            catch { return true; }
        }
    }

    [HarmonyPatch(typeof(Panel_Crafting), nameof(Panel_Crafting.RefreshSelectedBlueprint))]
    static class Progetti_Selected
    {
        static void Postfix(Panel_Crafting __instance)
        {
            try
            {
                var r = Progetti.Of(__instance.SelectedBPI);
                if (r == null) return;
                if (__instance.m_SelectedName != null) __instance.m_SelectedName.text = r.Title;
                if (__instance.m_SelectedDescription != null)
                {
                    string no = Progetti.Refusal(r, __instance.GetCurrentCraftingLocation());
                    __instance.m_SelectedDescription.text = r.Desc + (no != null ? "\n\n" + no : "");
                }
                var t = Progetti.Icon(r);
                if (t != null && __instance.m_SelectedImage != null) __instance.m_SelectedImage.mainTexture = t;
                if (r == Progetti.Sled && __instance.m_ItemStatsRoot != null) __instance.m_ItemStatsRoot.SetActive(false);   // weight and condition of the scrap metal: not the sled's
            }
            catch { }
        }
    }
}
