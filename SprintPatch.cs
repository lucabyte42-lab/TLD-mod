// While riding the sled the player does not run: the engine does the work.
// Without a sprint there is no stamina drain and no running animation of the hands; the sprint key becomes the sled's full throttle.
using HarmonyLib;
using Il2Cpp;

namespace SlittaDiLuca
{
    [HarmonyPatch(typeof(PlayerManager), nameof(PlayerManager.PlayerCanSprint))]
    static class NoSprintOnSled
    {
        static void Postfix(ref bool __result)
        {
            if (Sled.Riding) __result = false;
        }
    }
}
