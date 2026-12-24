using System.Collections.Generic;
using System.Linq;
using System.Text;
using PrisonerPanelRethemed.Genes;
using PrisonerPanelRethemed.Interaction;
using PrisonerPanelRethemed.Surgery;
using RimWorld;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed
{
    public struct PrisonBreakInfo
    {
        public bool Breaking;
        public bool Never;
        public float Days;
        public GeneDef PreventingGene;
        public string Reasons;
    }

    /// <summary>囚犯总览窗口与卡片共用的查询/操作（数据层，不含任何颜色）。</summary>
    public static class PrisonerQueries
    {
        public static List<Pawn> AllPrisoners()
        {
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return new List<Pawn>();
            }
            return map.mapPawns.PrisonersOfColony
                .Where(pawn => pawn != null && !pawn.IsShambler && !pawn.IsEntity)
                .ToList();
        }

        public static bool IsBloodfeedOn(Pawn pawn)
        {
            if (!ModsConfig.BiotechActive || pawn == null || pawn.BillStack == null || pawn.guest == null)
            {
                return false;
            }
            return pawn.IsPrisoner
                && pawn.guest.HasInteractionWith(mode => mode == PrisonerInteractionModeDefOf.Bloodfeed);
        }

        public static void SetBloodfeed(Pawn pawn, bool enabled)
        {
            if (!ModsConfig.BiotechActive || pawn == null || pawn.guest == null || !pawn.IsPrisoner)
            {
                return;
            }
            pawn.guest.ToggleNonExclusiveInteraction(PrisonerInteractionModeDefOf.Bloodfeed, enabled);
        }

        public static bool IsHemogenFarmOn(Pawn pawn)
        {
            if (!ModsConfig.BiotechActive || pawn == null || pawn.BillStack == null || pawn.guest == null)
            {
                return false;
            }
            return pawn.IsPrisoner
                && pawn.guest.HasInteractionWith(mode => mode == PrisonerInteractionModeDefOf.HemogenFarm);
        }

        public static void SetHemogenFarm(Pawn pawn, bool enabled)
        {
            if (!ModsConfig.BiotechActive || pawn == null || pawn.guest == null || !pawn.IsPrisoner)
            {
                return;
            }
            pawn.guest.ToggleNonExclusiveInteraction(PrisonerInteractionModeDefOf.HemogenFarm, enabled);
            Bill bill = pawn.BillStack?.Bills?.FirstOrDefault(x => x.recipe == RecipeDefOf.ExtractHemogenPack);
            if (enabled)
            {
                if (bill == null && SanguophageUtility.CanSafelyBeQueuedForHemogenExtraction(pawn))
                {
                    HealthCardUtility.CreateSurgeryBill(pawn, RecipeDefOf.ExtractHemogenPack, null);
                }
            }
            else if (bill != null)
            {
                pawn.BillStack.Bills.Remove(bill);
            }
        }

        public static bool HasStrip(Pawn pawn)
        {
            if (pawn == null || pawn.MapHeld == null)
            {
                return false;
            }
            return pawn.MapHeld.designationManager?.DesignationOn(pawn, DesignationDefOf.Strip) != null;
        }

        public static void SetStrip(Pawn pawn, bool enabled)
        {
            if (pawn == null || pawn.MapHeld == null || !pawn.Spawned)
            {
                return;
            }
            DesignationManager manager = pawn.MapHeld.designationManager;
            if (manager == null)
            {
                return;
            }
            Designation existing = manager.DesignationOn(pawn, DesignationDefOf.Strip);
            if (enabled)
            {
                if (existing == null)
                {
                    manager.AddDesignation(new Designation(pawn, DesignationDefOf.Strip));
                }
            }
            else if (existing != null)
            {
                manager.RemoveDesignation(existing);
            }
        }

        public static void StripAll()
        {
            StripAll(Find.CurrentMap);
        }

        public static void StripAll(Map map)
        {
            if (map != null)
            {
                StripAll(map.mapPawns.PrisonersOfColony);
            }
        }

        public static void StripAll(IEnumerable<Pawn> pawns)
        {
            if (pawns == null)
            {
                return;
            }
            foreach (Pawn pawn in pawns)
            {
                if (pawn == null || pawn.MapHeld == null || !pawn.Spawned || !pawn.IsPrisoner)
                {
                    continue;
                }
                if (!HasStrip(pawn))
                {
                    SetStrip(pawn, true);
                }
            }
        }

        public static void ClearAllStrips()
        {
            ClearAllStrips(Find.CurrentMap);
        }

        public static void ClearAllStrips(Map map)
        {
            if (map != null)
            {
                ClearAllStrips(map.mapPawns.PrisonersOfColony);
            }
        }

        public static void ClearAllStrips(IEnumerable<Pawn> pawns)
        {
            if (pawns == null)
            {
                return;
            }
            foreach (Pawn pawn in pawns)
            {
                if (pawn == null || pawn.MapHeld == null || !pawn.Spawned || !pawn.IsPrisoner)
                {
                    continue;
                }
                if (HasStrip(pawn))
                {
                    SetStrip(pawn, false);
                }
            }
        }

        public static PrisonBreakInfo GetPrisonBreak(Pawn pawn)
        {
            PrisonBreakInfo info = new PrisonBreakInfo { Reasons = string.Empty };
            if (pawn == null)
            {
                info.Never = true;
                return info;
            }
            info.Breaking = PrisonBreakUtility.IsPrisonBreaking(pawn);
            if (info.Breaking)
            {
                info.Days = -1f;
                return info;
            }
            StringBuilder reasons = new StringBuilder();
            info.Days = PrisonBreakUtility.InitiatePrisonBreakMtbDays(pawn, reasons, ignoreAsleep: true);
            if (info.Days < 0f)
            {
                info.Never = true;
                if (PrisonBreakUtility.GenePreventsPrisonBreaking(pawn, out Gene gene) && gene?.def != null)
                {
                    info.PreventingGene = gene.def;
                    reasons.AppendLineIfNotEmpty();
                    reasons.Append((string)"PrisonBreakingDisabledDueToGene".Translate(gene.def.Named("GENE")));
                }
            }
            info.Reasons = reasons.ToString();
            return info;
        }

        public static string PrisonBreakSummary(Pawn pawn)
        {
            PrisonBreakInfo info = GetPrisonBreak(pawn);
            if (info.Breaking)
            {
                return "CurrentlyPrisonBreaking".Translate();
            }
            if (info.Never)
            {
                return "Never".Translate();
            }
            return "PeriodDays".Translate((int)info.Days);
        }

        public static float MarketValue(Pawn pawn)
        {
            return pawn == null ? 0f : pawn.GetStatValue(StatDefOf.MarketValue);
        }

        public static string MarketValueText(Pawn pawn)
        {
            return MarketValue(pawn).ToStringMoney();
        }

        public static float ResistanceOf(Pawn pawn)
        {
            if (pawn == null || pawn.guest == null || !pawn.guest.Recruitable)
            {
                return float.MaxValue;
            }
            return pawn.guest.Resistance;
        }

        public static string ResistanceText(Pawn pawn)
        {
            if (pawn == null || pawn.guest == null)
            {
                return string.Empty;
            }
            if (!pawn.guest.Recruitable)
            {
                return "NonRecruitable".Translate();
            }
            float resistance = pawn.guest.Resistance;
            float shown = resistance > 0f ? Mathf.Max(0.1f, resistance) : 0f;
            return shown.ToString("F1");
        }

        public static List<GeneDef> MatchedGenes(Pawn pawn)
        {
            if (!ModsConfig.BiotechActive || pawn?.genes?.GenesListForReading == null)
            {
                return new List<GeneDef>();
            }
            List<GeneDef> selected = GeneExtractionStorage.Instance?.GetSelectedGenes();
            HashSet<GeneDef> excluded = GeneExtractionService.GetStoredBankGenesIfEnabled(
                pawn?.MapHeld ?? Find.CurrentMap);
            return GeneExtractionService.GetCommonGenes(pawn, selected, excluded);
        }

        public static int MatchedGeneCount(Pawn pawn)
        {
            return MatchedGenes(pawn).Count;
        }

        public static bool IsEligibleForExtraction(Pawn pawn)
        {
            List<GeneDef> selected = GeneExtractionStorage.Instance?.GetSelectedGenes();
            HashSet<GeneDef> excluded = GeneExtractionService.GetStoredBankGenesIfEnabled(
                pawn?.MapHeld ?? Find.CurrentMap);
            return GeneExtractionService.IsEligibleForExtraction(pawn, selected, excluded);
        }

        public static string SurgeryPolicyLabel(Pawn pawn)
        {
            SurgeryPolicyStorage storage = SurgeryPolicyStorage.Instance;
            if (storage == null || pawn == null)
            {
                return "None".Translate();
            }
            SurgeryPolicy policy = storage.GetPawnSurgeryPolicy(pawn);
            return policy != null ? policy.RenamableLabel : "None".Translate();
        }

        public static PrisonerInteractionModeDef ExclusiveMode(Pawn pawn)
        {
            return pawn?.guest?.ExclusiveInteractionMode;
        }

        public static bool IsOngoingMode(Pawn pawn, PrisonerInteractionModeDef mode)
        {
            return PrisonerInteractionUtils.IsOngoing(pawn, mode);
        }

        public static bool IsOngoingMode(Pawn pawn, Def mode)
        {
            return mode is PrisonerInteractionModeDef interactionMode
                && PrisonerInteractionUtils.IsOngoing(pawn, interactionMode);
        }
    }
}
