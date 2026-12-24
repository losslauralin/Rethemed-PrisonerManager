using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed.Genes
{
    /// <summary>基因提取方案（玩家选择的基因集合与启用状态），随存档保存。</summary>
    public class GeneExtractionStorage : GameComponent
    {
        private int _dataVersion = 1;
        private bool _isOpen = false;
        private bool _skipStoredInBank = false;
        private List<GeneDef> _selectedGenes = new List<GeneDef>();

        public static GeneExtractionStorage Instance { get; private set; }

        public GeneExtractionStorage()
        {
        }

        public GeneExtractionStorage(Game game)
        {
            Instance = this;
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref _dataVersion, "dataVersion", 1);
            Scribe_Values.Look(ref _isOpen, "isOpen", defaultValue: false);
            Scribe_Values.Look(ref _skipStoredInBank, "skipStoredInBank", defaultValue: false);
            Scribe_Collections.Look(ref _selectedGenes, "selectedGenes", LookMode.Def);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && _selectedGenes == null)
            {
                _selectedGenes = new List<GeneDef>();
            }
        }

        public List<GeneDef> GetSelectedGenes()
        {
            if (_selectedGenes == null)
            {
                _selectedGenes = new List<GeneDef>();
            }
            return _selectedGenes;
        }

        public void SetSelectedGenes(List<GeneDef> genes)
        {
            _selectedGenes = genes ?? new List<GeneDef>();
            GeneExtractionService.ResetInterval();
            GeneExtractionService.AssignOne();
        }

        public bool SkipStoredInBank => _skipStoredInBank;

        public void SetSkipStoredInBank(bool value)
        {
            _skipStoredInBank = value;
            GeneExtractionService.ResetInterval();
            if (IsOpen())
            {
                GeneExtractionService.AssignOne();
            }
        }

        public void ApplyPolicy(List<GeneDef> genes, bool skipStoredInBank)
        {
            _selectedGenes = genes ?? new List<GeneDef>();
            _skipStoredInBank = skipStoredInBank;
            GeneExtractionService.ResetInterval();
            if (IsOpen())
            {
                GeneExtractionService.AssignOne();
            }
        }

        public bool IsOpen()
        {
            return _isOpen;
        }

        public void Open()
        {
            _isOpen = true;
            GeneExtractionService.ResetInterval();
            GeneExtractionService.AssignOne();
        }

        public void Close()
        {
            _isOpen = false;
        }
    }

    /// <summary>按 CurrentCheckInterval 节流调用 GeneExtractionService.AssignMany()。</summary>
    public class GeneExtractionScheduler : GameComponent
    {
        private int _ticksSinceLastCheck = 0;

        public static GeneExtractionScheduler Instance { get; private set; }

        public GeneExtractionScheduler()
        {
        }

        public GeneExtractionScheduler(Game game)
        {
            Instance = this;
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            GeneExtractionStorage storage = GeneExtractionStorage.Instance;
            if (storage == null || !storage.IsOpen())
            {
                return;
            }
            _ticksSinceLastCheck++;
            if (_ticksSinceLastCheck < GeneExtractionService.CurrentCheckInterval)
            {
                return;
            }
            _ticksSinceLastCheck = 0;
            if (GeneExtractionService.AssignMany())
            {
                GeneExtractionService.ResetInterval();
            }
            else
            {
                GeneExtractionService.CurrentCheckInterval = Mathf.Min(
                    GeneExtractionService.CurrentCheckInterval * 2,
                    GeneExtractionService.MaxCheckInterval);
            }
        }
    }

    /// <summary>基因提取方案的查询、匹配与自动分配（移植原版 GeneAllocator / GeneUtils）。</summary>
    public static class GeneExtractionService
    {
        public const int BaseCheckInterval = 600;
        public const int MaxCheckInterval = 25920000;

        public static int CurrentCheckInterval = BaseCheckInterval;

        private static List<ThingDef> genepackContainerDefs;
        private static Map cachedBankMap;
        private static int cachedBankFrame = -1;
        private static HashSet<GeneDef> cachedBankGenes;

        public static void ResetInterval()
        {
            CurrentCheckInterval = BaseCheckInterval;
        }

        public static List<GeneDef> ExtractableGenes()
        {
            if (!ModsConfig.BiotechActive)
            {
                return new List<GeneDef>();
            }
            return DefDatabase<GeneDef>.AllDefs
                .Where(gene => gene != null && gene.passOnDirectly && gene.biostatArc == 0)
                .ToList();
        }

        private static List<ThingDef> GenepackContainerDefs()
        {
            if (genepackContainerDefs == null)
            {
                genepackContainerDefs = DefDatabase<ThingDef>.AllDefs
                    .Where(def => def != null && def.comps != null
                        && def.comps.Any(comp => comp is CompProperties_GenepackContainer))
                    .ToList();
            }
            return genepackContainerDefs;
        }

        /// <summary>收集当前地图玩家基因库中任意基因包已包含的基因，按 (map, frame) 做单帧缓存。</summary>
        public static HashSet<GeneDef> CollectStoredBankGenes(Map map)
        {
            if (map == null)
            {
                return new HashSet<GeneDef>();
            }
            if (cachedBankGenes != null && cachedBankMap == map && cachedBankFrame == Time.frameCount)
            {
                return cachedBankGenes;
            }

            HashSet<GeneDef> storedGenes = new HashSet<GeneDef>();
            Faction player = Faction.OfPlayer;
            List<ThingDef> containerDefs = GenepackContainerDefs();
            for (int i = 0; i < containerDefs.Count; i++)
            {
                List<Thing> things = map.listerThings.ThingsOfDef(containerDefs[i]);
                if (things == null)
                {
                    continue;
                }
                for (int j = 0; j < things.Count; j++)
                {
                    Thing thing = things[j];
                    if (thing == null || thing.Faction != player)
                    {
                        continue;
                    }
                    CompGenepackContainer container = (thing as ThingWithComps)?.GetComp<CompGenepackContainer>();
                    if (container?.innerContainer == null)
                    {
                        continue;
                    }
                    foreach (Thing item in container.innerContainer)
                    {
                        if (!(item is Genepack genepack))
                        {
                            continue;
                        }
                        List<GeneDef> genes = genepack.GeneSet?.GenesListForReading;
                        if (genes == null)
                        {
                            continue;
                        }
                        for (int k = 0; k < genes.Count; k++)
                        {
                            if (genes[k] != null)
                            {
                                storedGenes.Add(genes[k]);
                            }
                        }
                    }
                }
            }

            cachedBankMap = map;
            cachedBankFrame = Time.frameCount;
            cachedBankGenes = storedGenes;
            return storedGenes;
        }

        public static HashSet<GeneDef> GetStoredBankGenesIfEnabled(Map map)
        {
            return GeneExtractionStorage.Instance?.SkipStoredInBank == true
                ? CollectStoredBankGenes(map)
                : null;
        }

        public static bool HasAnyGeneFromList(Pawn pawn, List<GeneDef> targetGenes,
            HashSet<GeneDef> excludedGenes = null)
        {
            if (pawn?.genes?.GenesListForReading == null || targetGenes == null || targetGenes.Count == 0)
            {
                return false;
            }
            List<Gene> pawnGenes = pawn.genes.GenesListForReading;
            for (int i = 0; i < pawnGenes.Count; i++)
            {
                Gene gene = pawnGenes[i];
                if (gene?.def == null)
                {
                    continue;
                }
                if (excludedGenes != null && excludedGenes.Contains(gene.def))
                {
                    continue;
                }
                for (int j = 0; j < targetGenes.Count; j++)
                {
                    if (targetGenes[j] != null && gene.def == targetGenes[j])
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static List<GeneDef> GetCommonGenes(Pawn pawn, List<GeneDef> targetGenes,
            HashSet<GeneDef> excludedGenes = null)
        {
            List<GeneDef> result = new List<GeneDef>();
            if (pawn?.genes?.GenesListForReading == null || targetGenes == null || targetGenes.Count == 0)
            {
                return result;
            }
            List<Gene> pawnGenes = pawn.genes.GenesListForReading;
            for (int i = 0; i < pawnGenes.Count; i++)
            {
                Gene gene = pawnGenes[i];
                if (gene?.def == null)
                {
                    continue;
                }
                if (excludedGenes != null && excludedGenes.Contains(gene.def))
                {
                    continue;
                }
                for (int j = 0; j < targetGenes.Count; j++)
                {
                    if (targetGenes[j] != null && gene.def == targetGenes[j])
                    {
                        result.Add(gene.def);
                        break;
                    }
                }
            }
            return result;
        }

        public static bool IsEligibleForExtraction(Pawn pawn, List<GeneDef> selected,
            HashSet<GeneDef> excludedGenes = null)
        {
            if (pawn == null || pawn.Dead || pawn.health?.hediffSet == null)
            {
                return false;
            }
            if (!HasAnyGeneFromList(pawn, selected, excludedGenes))
            {
                return false;
            }
            HediffSet hediffSet = pawn.health.hediffSet;
            if (hediffSet.HasHediff(HediffDefOf.XenogermReplicating))
            {
                return false;
            }
            if (hediffSet.HasHediff(HediffDefOf.XenogermLossShock))
            {
                return false;
            }
            return true;
        }

        /// <summary>给一台空闲基因提取器分配一个合适的囚犯（原版 ExecuteGeneExtraction）。</summary>
        public static void AssignOne()
        {
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return;
            }
            GeneExtractionStorage storage = GeneExtractionStorage.Instance;
            if (storage == null || !storage.IsOpen() || !CanStart(map, storage))
            {
                return;
            }
            List<Building_GeneExtractor> extractors = map.listerBuildings
                .AllBuildingsColonistOfClass<Building_GeneExtractor>()
                .ToList();
            Building_GeneExtractor available = extractors.FirstOrDefault(extractor =>
                extractor != null && !extractor.Working && extractor.PowerOn && extractor.SelectedPawn == null);
            if (available == null)
            {
                return;
            }
            List<GeneDef> selected = storage.GetSelectedGenes();
            HashSet<GeneDef> excluded = GetStoredBankGenesIfEnabled(map);
            HashSet<Pawn> assignedPawns = CollectAssignedPawns(map);
            List<Pawn> prisoners = map.mapPawns.PrisonersOfColony
                .Where(pawn => pawn != null && pawn.Spawned && pawn.IsPrisonerOfColony)
                .ToList();
            Pawn chosen = prisoners.FirstOrDefault(pawn =>
                available.CanAcceptPawn(pawn).Accepted
                && IsEligibleForExtraction(pawn, selected, excluded)
                && !assignedPawns.Contains(pawn));
            if (chosen != null)
            {
                available.SelectedPawn = chosen;
            }
        }

        /// <summary>给所有空闲基因提取器分配合适的囚犯（原版 ExecuteGeneExtractionByPawns）。
        /// 成功找到可提取的囚犯返回 true，调度器据此重置/加倍检查间隔。</summary>
        public static bool AssignMany()
        {
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return false;
            }
            GeneExtractionStorage storage = GeneExtractionStorage.Instance;
            if (storage == null || !storage.IsOpen() || !CanStart(map, storage))
            {
                return false;
            }
            HashSet<Pawn> assignedPawns = CollectAssignedPawns(map);
            List<Building_GeneExtractor> extractors = map.listerBuildings
                .AllBuildingsColonistOfClass<Building_GeneExtractor>()
                .Where(extractor => extractor != null && !extractor.Working && extractor.PowerOn && extractor.SelectedPawn == null)
                .ToList();
            if (extractors.Count == 0)
            {
                return false;
            }
            List<Pawn> prisoners = map.mapPawns.PrisonersOfColony
                .Where(pawn => pawn != null && pawn.Spawned && pawn.IsPrisonerOfColony)
                .ToList();
            if (prisoners.Count == 0)
            {
                return false;
            }
            List<GeneDef> selected = storage.GetSelectedGenes();
            HashSet<GeneDef> excluded = GetStoredBankGenesIfEnabled(map);
            bool anyEligible = false;
            for (int i = 0; i < prisoners.Count; i++)
            {
                Pawn pawn = prisoners[i];
                if (assignedPawns.Contains(pawn))
                {
                    continue;
                }
                if (!IsEligibleForExtraction(pawn, selected, excluded))
                {
                    continue;
                }
                anyEligible = true;
                for (int j = 0; j < extractors.Count; j++)
                {
                    Building_GeneExtractor extractor = extractors[j];
                    if (extractor == null)
                    {
                        extractors.RemoveAt(j);
                        j--;
                        continue;
                    }
                    if (extractor.CanAcceptPawn(pawn).Accepted)
                    {
                        extractor.SelectedPawn = pawn;
                        assignedPawns.Add(pawn);
                        extractors.RemoveAt(j);
                        break;
                    }
                }
                if (extractors.Count == 0)
                {
                    break;
                }
            }
            return anyEligible;
        }

        public static int CountMatchingPrisoners(Map map, List<GeneDef> selected)
        {
            if (map == null)
            {
                return 0;
            }
            HashSet<GeneDef> excluded = GetStoredBankGenesIfEnabled(map);
            return map.mapPawns.PrisonersOfColony.Count(pawn =>
                pawn != null && pawn.Spawned && pawn.IsPrisonerOfColony
                && IsEligibleForExtraction(pawn, selected, excluded));
        }

        public static int CountFreeExtractors(Map map)
        {
            if (map == null)
            {
                return 0;
            }
            return map.listerBuildings.AllBuildingsColonistOfClass<Building_GeneExtractor>().Count(extractor =>
                extractor != null && !extractor.Working && extractor.PowerOn && extractor.SelectedPawn == null);
        }

        private static bool CanStart(Map map, GeneExtractionStorage storage)
        {
            if (map == null || storage == null || storage.GetSelectedGenes().Count == 0)
            {
                return false;
            }
            return map.mapPawns.PrisonersOfColony.Any(pawn => pawn != null && pawn.Spawned && pawn.IsPrisonerOfColony);
        }

        private static HashSet<Pawn> CollectAssignedPawns(Map map)
        {
            HashSet<Pawn> assignedPawns = new HashSet<Pawn>();
            if (map == null)
            {
                return assignedPawns;
            }
            foreach (Building_Enterable enterable in map.listerBuildings.AllBuildingsColonistOfClass<Building_Enterable>())
            {
                if (enterable != null && enterable.SelectedPawn != null)
                {
                    assignedPawns.Add(enterable.SelectedPawn);
                }
            }
            return assignedPawns;
        }
    }
}
