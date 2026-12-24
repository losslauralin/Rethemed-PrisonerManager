using System;
using System.Reflection;
using HarmonyLib;
using PrisonerPanelRethemed.Genes;
using PrisonerPanelRethemed.Interaction;
using PrisonerPanelRethemed.Surgery;
using RimWorld;
using Verse;

namespace PrisonerPanelRethemed.Patches
{
    /// <summary>囚犯被玩家捕获时自动套用手术方案、血原质/汲血、互动模式默认设置。</summary>
    [HarmonyPatch(typeof(Pawn_GuestTracker), "SetGuestStatus")]
    public static class CaptureDefaultsPatch
    {
        private static readonly FieldInfo PawnField = AccessTools.Field(typeof(Pawn_GuestTracker), "pawn");

        private static void Prefix(Pawn_GuestTracker __instance, Faction newHost, GuestStatus guestStatus, out bool __state)
        {
            __state = guestStatus == GuestStatus.Prisoner
                && newHost != null
                && newHost.IsPlayer
                && __instance != null
                && __instance.IsPrisoner
                && __instance.HostFaction == newHost;
        }

        private static void Postfix(Pawn_GuestTracker __instance, Faction newHost, GuestStatus guestStatus, bool __state)
        {
            if (__state)
            {
                return;
            }
            if (guestStatus != GuestStatus.Prisoner || newHost == null || !newHost.IsPlayer)
            {
                return;
            }
            try
            {
                Pawn pawn = __instance == null ? null : PawnField?.GetValue(__instance) as Pawn;
                if (pawn == null)
                {
                    return;
                }

                SurgeryPolicyStorage.Instance?.ApplyDefaultSurgeryPolicy(pawn);

                PrisonerPanelRethemedSettings settings = PrisonerPanelRethemedMod.Settings;
                if (settings != null && settings.defaultBloodfeed)
                {
                    PrisonerQueries.SetBloodfeed(pawn, true);
                }
                if (settings != null && settings.defaultHemogenFarm)
                {
                    PrisonerQueries.SetHemogenFarm(pawn, true);
                }

                InteractionSettingStorage.Instance?.SetPrisonerInteractionModeForPawn(pawn);
                GeneExtractionService.ResetInterval();
            }
            catch (Exception e)
            {
                Log.WarningOnce(PrisonerPanelRethemedMod.LogTag + " capture defaults failed: " + e, 0x50A1E5);
            }
        }
    }
}
