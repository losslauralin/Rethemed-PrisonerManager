using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PrisonerPanelRethemed.Surgery
{
    public class PawnSurgeryPolicyPair : IExposable
    {
        public int pawnID;
        public int policyID = -1;
        public SurgeryPolicy SurgeryPolicy;

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnID, "pawnID", 0);
            Scribe_Values.Look(ref policyID, "policyID", -1);
        }
    }

    /// <summary>囚犯手术方案存储（移植原版 PawnSurgeryPolicyStorage）。</summary>
    public class SurgeryPolicyStorage : GameComponent
    {
        public SurgeryPolicy NonePolicy = new SurgeryPolicy(1, "None".Translate());
        public SurgeryPolicy ClearPolicy = new SurgeryPolicy(2, "PrisonerPanelRethemed.Surgery.ClearPolicy".Translate());

        private SurgeryPolicy _defaultPolicy;
        private List<PawnSurgeryPolicyPair> _pawnPolicyPairs = new List<PawnSurgeryPolicyPair>();
        private List<SurgeryPolicy> _allSurgeryPolicy = new List<SurgeryPolicy>();

        [Unsaved(false)]
        private Dictionary<SurgeryPolicy, HashSet<Pawn>> _policyToPawnsMap = new Dictionary<SurgeryPolicy, HashSet<Pawn>>();

        [Unsaved(false)]
        private static readonly Dictionary<Pawn, SurgeryPolicy> _pawnPolicies = new Dictionary<Pawn, SurgeryPolicy>();

        private int _dataVersion = 3;
        private int _defaultPolicyID = -1;

        public static SurgeryPolicyStorage Instance { get; private set; }

        public static IEnumerable<RecipeDef> AllRecipes =>
            DefDatabase<RecipeDef>.AllDefs.Where(recipe => recipe != null && recipe.IsSurgery);

        public SurgeryPolicyStorage()
        {
        }

        public SurgeryPolicyStorage(Game game)
        {
            Instance = this;
            InitializeDefaultPolicies();
        }

        private void InitializeDefaultPolicies()
        {
            if (_allSurgeryPolicy == null)
            {
                _allSurgeryPolicy = new List<SurgeryPolicy>();
            }
            if (_allSurgeryPolicy.Count == 0)
            {
                _defaultPolicy = NonePolicy;
                _allSurgeryPolicy.Clear();
                _allSurgeryPolicy.Add(NonePolicy);
                _allSurgeryPolicy.Add(ClearPolicy);
            }
        }

        public override void FinalizeInit()
        {
            _pawnPolicies.Clear();
            _policyToPawnsMap.Clear();
            NormalizeBasePolicies();
            ResolvePoliciesAfterLoad();
            if (_pawnPolicyPairs == null)
            {
                _pawnPolicyPairs = new List<PawnSurgeryPolicyPair>();
            }
            Dictionary<int, SurgeryPolicy> assignedByPawn = new Dictionary<int, SurgeryPolicy>();
            for (int i = 0; i < _pawnPolicyPairs.Count; i++)
            {
                PawnSurgeryPolicyPair pair = _pawnPolicyPairs[i];
                if (pair == null || assignedByPawn.ContainsKey(pair.pawnID))
                {
                    continue;
                }
                assignedByPawn[pair.pawnID] = pair.SurgeryPolicy ?? NonePolicy;
            }
            List<Pawn> prisoners = Find.Maps.SelectMany(map => map.mapPawns.PrisonersOfColony).ToList();
            for (int i = 0; i < prisoners.Count; i++)
            {
                Pawn pawn = prisoners[i];
                if (!ShouldApplyPolicy(pawn))
                {
                    continue;
                }
                if (assignedByPawn.TryGetValue(pawn.thingIDNumber, out SurgeryPolicy policy) && policy != null)
                {
                    _pawnPolicies[pawn] = policy;
                }
                else
                {
                    _pawnPolicies[pawn] = NonePolicy;
                }
            }
            RebuildPolicyToPawnsMap();
        }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                if (_pawnPolicyPairs == null)
                {
                    _pawnPolicyPairs = new List<PawnSurgeryPolicyPair>();
                }
                _pawnPolicyPairs.Clear();
                foreach (KeyValuePair<Pawn, SurgeryPolicy> pawnPolicy in _pawnPolicies)
                {
                    if (pawnPolicy.Key == null)
                    {
                        continue;
                    }
                    _pawnPolicyPairs.Add(new PawnSurgeryPolicyPair
                    {
                        pawnID = pawnPolicy.Key.thingIDNumber,
                        policyID = pawnPolicy.Value?.id ?? NonePolicy.id
                    });
                }
                _defaultPolicyID = _defaultPolicy?.id ?? NonePolicy.id;
            }

            Scribe_Values.Look(ref _dataVersion, "dataVersion", 1);
            Scribe_Collections.Look(ref _pawnPolicyPairs, "pawnPolicyPairs", LookMode.Deep);
            Scribe_Collections.Look(ref _allSurgeryPolicy, "allSurgeryPolicy", LookMode.Deep);
            Scribe_Values.Look(ref _defaultPolicyID, "defaultPolicyID", -1);

            if (Scribe.mode == LoadSaveMode.LoadingVars && _dataVersion < 2)
            {
                FixLegacyData();
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (_pawnPolicyPairs == null)
                {
                    _pawnPolicyPairs = new List<PawnSurgeryPolicyPair>();
                }
                if (_allSurgeryPolicy == null)
                {
                    _allSurgeryPolicy = new List<SurgeryPolicy>();
                }
            }
            _dataVersion = 3;
        }

        private void NormalizeBasePolicies()
        {
            if (_allSurgeryPolicy == null)
            {
                _allSurgeryPolicy = new List<SurgeryPolicy>();
            }
            for (int i = 0; i < _allSurgeryPolicy.Count; i++)
            {
                SurgeryPolicy policy = _allSurgeryPolicy[i];
                if (policy == null)
                {
                    continue;
                }
                if (policy.id == NonePolicy.id)
                {
                    _allSurgeryPolicy[i] = NonePolicy;
                }
                else if (policy.id == ClearPolicy.id)
                {
                    _allSurgeryPolicy[i] = ClearPolicy;
                }
            }
            if (!_allSurgeryPolicy.Any(policy => policy != null && policy.id == NonePolicy.id))
            {
                _allSurgeryPolicy.Insert(0, NonePolicy);
            }
            if (!_allSurgeryPolicy.Any(policy => policy != null && policy.id == ClearPolicy.id))
            {
                _allSurgeryPolicy.Add(ClearPolicy);
            }
        }

        private void ResolvePoliciesAfterLoad()
        {
            _defaultPolicy = FindPolicyById(_defaultPolicyID) ?? NonePolicy;
            if (_pawnPolicyPairs == null)
            {
                _pawnPolicyPairs = new List<PawnSurgeryPolicyPair>();
                return;
            }
            for (int i = 0; i < _pawnPolicyPairs.Count; i++)
            {
                PawnSurgeryPolicyPair pair = _pawnPolicyPairs[i];
                if (pair != null)
                {
                    pair.SurgeryPolicy = FindPolicyById(pair.policyID) ?? NonePolicy;
                }
            }
        }

        private SurgeryPolicy FindPolicyById(int id)
        {
            if (_allSurgeryPolicy == null)
            {
                return null;
            }
            return _allSurgeryPolicy.FirstOrDefault(policy => policy != null && policy.id == id);
        }

        private void FixLegacyData()
        {
            if (_allSurgeryPolicy == null)
            {
                return;
            }
            for (int i = 0; i < _allSurgeryPolicy.Count; i++)
            {
                SurgeryPolicy policy = _allSurgeryPolicy[i];
                if (policy != null && policy.RecipeFilter != null && policy.RecipeFilter.Race == null)
                {
                    policy.RecipeFilter.Race = RaceUtils.DefaultRace();
                }
            }
        }

        private void RebuildPolicyToPawnsMap()
        {
            if (_policyToPawnsMap == null)
            {
                _policyToPawnsMap = new Dictionary<SurgeryPolicy, HashSet<Pawn>>();
            }
            _policyToPawnsMap.Clear();
            if (_pawnPolicyPairs == null)
            {
                _pawnPolicyPairs = new List<PawnSurgeryPolicyPair>();
            }
            Dictionary<int, SurgeryPolicy> assignedByPawn = new Dictionary<int, SurgeryPolicy>();
            for (int i = 0; i < _pawnPolicyPairs.Count; i++)
            {
                PawnSurgeryPolicyPair pair = _pawnPolicyPairs[i];
                if (pair == null || assignedByPawn.ContainsKey(pair.pawnID))
                {
                    continue;
                }
                assignedByPawn[pair.pawnID] = pair.SurgeryPolicy ?? NonePolicy;
            }
            List<Pawn> prisoners = Find.Maps.SelectMany(map => map.mapPawns.PrisonersOfColony).ToList();
            for (int i = 0; i < prisoners.Count; i++)
            {
                Pawn pawn = prisoners[i];
                SurgeryPolicy policy = NonePolicy;
                if (assignedByPawn.TryGetValue(pawn.thingIDNumber, out SurgeryPolicy assigned) && assigned != null)
                {
                    policy = assigned;
                }
                if (!_policyToPawnsMap.TryGetValue(policy, out HashSet<Pawn> set))
                {
                    set = new HashSet<Pawn>();
                    _policyToPawnsMap[policy] = set;
                }
                set.Add(pawn);
            }
        }

        public SurgeryPolicy GetDefaultPolicy()
        {
            return _defaultPolicy ?? NonePolicy;
        }

        public List<SurgeryPolicy> GetAllSurgeryPolicy()
        {
            if (_allSurgeryPolicy == null)
            {
                _allSurgeryPolicy = new List<SurgeryPolicy>();
            }
            return _allSurgeryPolicy;
        }

        public void AddSurgeryPolicy(SurgeryPolicy policy)
        {
            if (policy == null)
            {
                return;
            }
            if (_allSurgeryPolicy == null)
            {
                _allSurgeryPolicy = new List<SurgeryPolicy>();
            }
            _allSurgeryPolicy.Add(policy);
        }

        public void RemoveSurgeryPolicy(SurgeryPolicy policy)
        {
            _allSurgeryPolicy?.Remove(policy);
        }

        public bool SetPolicyForPawn(Pawn pawn, SurgeryPolicy policy)
        {
            if (pawn == null)
            {
                return false;
            }
            SurgeryPolicy surgeryPolicy = IsNullPolicy(policy) ? NonePolicy : policy;
            if (_policyToPawnsMap == null)
            {
                _policyToPawnsMap = new Dictionary<SurgeryPolicy, HashSet<Pawn>>();
            }
            if (_pawnPolicies.TryGetValue(pawn, out SurgeryPolicy previous)
                && previous != null
                && _policyToPawnsMap.TryGetValue(previous, out HashSet<Pawn> previousSet))
            {
                previousSet.Remove(pawn);
            }
            _pawnPolicies[pawn] = surgeryPolicy;
            if (!_policyToPawnsMap.TryGetValue(surgeryPolicy, out HashSet<Pawn> set))
            {
                set = new HashSet<Pawn>();
                _policyToPawnsMap[surgeryPolicy] = set;
            }
            set.Add(pawn);
            return true;
        }

        public SurgeryPolicy GetPolicyForPawn(Pawn pawn)
        {
            if (pawn != null && _pawnPolicies.TryGetValue(pawn, out SurgeryPolicy policy) && policy != null)
            {
                if (IsClearPolicy(policy))
                {
                    return ClearPolicy;
                }
                return policy;
            }
            return NonePolicy;
        }

        public void RemovePawn(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            if (_pawnPolicies.TryGetValue(pawn, out SurgeryPolicy policy))
            {
                _pawnPolicies.Remove(pawn);
                if (_policyToPawnsMap != null
                    && policy != null
                    && _policyToPawnsMap.TryGetValue(policy, out HashSet<Pawn> set))
                {
                    set.Remove(pawn);
                }
            }
        }

        public IEnumerable<Pawn> GetAllPawns()
        {
            return _pawnPolicies.Keys.ToList();
        }

        public List<Pawn> GetPawnsAssignedTo(SurgeryPolicy policy)
        {
            if (policy == null)
            {
                return new List<Pawn>();
            }
            if (_policyToPawnsMap == null)
            {
                _policyToPawnsMap = new Dictionary<SurgeryPolicy, HashSet<Pawn>>();
            }
            if (_policyToPawnsMap.TryGetValue(policy, out HashSet<Pawn> set) && set != null)
            {
                return set.Where(pawn => pawn != null).ToList();
            }
            return new List<Pawn>();
        }

        public void SetDefaultSurgeryPolicy(SurgeryPolicy policy)
        {
            if (!IsClearPolicy(policy))
            {
                _defaultPolicy = policy;
            }
        }

        public void ApplyDefaultSurgeryPolicy(Pawn pawn)
        {
            SurgeryPolicy policy = _defaultPolicy ?? NonePolicy;
            SetPawnSurgeryPolicy(pawn, policy);
        }

        public SurgeryPolicy GetPawnSurgeryPolicy(Pawn pawn)
        {
            if (pawn == null)
            {
                return NonePolicy;
            }
            return GetPolicyForPawn(pawn);
        }

        public void SetPawnSurgeryPolicy(Pawn pawn, SurgeryPolicy policy)
        {
            if (pawn == null)
            {
                return;
            }
            if (_policyToPawnsMap == null)
            {
                _policyToPawnsMap = new Dictionary<SurgeryPolicy, HashSet<Pawn>>();
            }
            if (IsNullPolicy(policy))
            {
                if (SetPolicyForPawn(pawn, NonePolicy)
                    && _policyToPawnsMap.TryGetValue(NonePolicy, out HashSet<Pawn> noneSet))
                {
                    noneSet.Add(pawn);
                }
                return;
            }
            SurgeryPolicy current = GetPolicyForPawn(pawn);
            if (current == policy || (current != null && current.id == policy.id))
            {
                return;
            }
            if (IsClearPolicy(policy))
            {
                ClearSurgeryPolicyForPawn(pawn);
                return;
            }
            if (!SetPolicyForPawn(pawn, policy))
            {
                return;
            }
            UpdatePawnMedicalBills(pawn, policy);
        }

        public AcceptanceReport TryDeleteSurgeryPolicy(SurgeryPolicy policy)
        {
            if (IsNonePolicy(policy) || IsClearPolicy(policy))
            {
                return new AcceptanceReport("PrisonerPanelRethemed.Surgery.DeleteReportBase".Translate());
            }
            if (policy == _defaultPolicy)
            {
                return new AcceptanceReport("PrisonerPanelRethemed.Surgery.DeleteReportDefault".Translate());
            }
            List<Pawn> assigned = GetPawnsAssignedTo(policy);
            if (assigned.Count > 0)
            {
                string names = string.Join(", ", assigned.Select(pawn => pawn.Name?.ToStringShort ?? pawn.LabelShort));
                return new AcceptanceReport("PrisonerPanelRethemed.Surgery.DeleteReportInUse".Translate(names));
            }
            RemoveSurgeryPolicy(policy);
            return true;
        }

        public SurgeryPolicy CreateSurgeryPolicy()
        {
            int nextId = GetAllSurgeryPolicy()
                .Where(policy => policy != null)
                .Select(policy => policy.id)
                .DefaultIfEmpty(0)
                .Max() + 1;
            SurgeryPolicy created = new SurgeryPolicy(nextId,
                "PrisonerPanelRethemed.Surgery.PolicyTitle".Translate() + nextId.ToString());
            AddSurgeryPolicy(created);
            return created;
        }

        public SurgeryPolicy ImportPolicy(SurgeryPolicy template)
        {
            if (template == null)
            {
                return null;
            }
            SurgeryPolicy imported = template.Clone();
            int missingRecipes = imported.RecipeFilter.RepairCopy(out bool raceMissing);
            int nextId = GetAllSurgeryPolicy()
                .Where(policy => policy != null)
                .Select(policy => policy.id)
                .DefaultIfEmpty(0)
                .Max() + 1;
            imported.id = nextId;

            string baseLabel = template.label ?? string.Empty;
            string label = baseLabel;
            int suffix = 2;
            while (GetAllSurgeryPolicy().Any(policy => policy != null && policy.label == label))
            {
                label = baseLabel + " (" + suffix.ToString() + ")";
                suffix++;
            }
            imported.label = label;
            AddSurgeryPolicy(imported);

            if (raceMissing)
            {
                Messages.Message("PrisonerPanelRethemed.Surgery.Templates.RaceMissing".Translate(),
                    MessageTypeDefOf.CautionInput, historical: false);
            }
            if (missingRecipes > 0)
            {
                Messages.Message("PrisonerPanelRethemed.Surgery.Templates.RecipesMissing".Translate(missingRecipes),
                    MessageTypeDefOf.CautionInput, historical: false);
            }
            return imported;
        }

        public void UpdatePawnMedicalBills(Pawn pawn, SurgeryPolicy policy)
        {
            if (policy == null || policy.RecipeFilter == null)
            {
                return;
            }
            if (!ShouldApplyPolicy(pawn))
            {
                return;
            }
            ThingDef race = pawn.def ?? policy.RecipeFilter.Race ?? RaceUtils.DefaultRace();
            BillStack billStack = pawn.health?.surgeryBills;
            if (billStack == null || IsNonePolicy(policy))
            {
                return;
            }
            List<RecipeFilterItem> items = policy.RecipeFilter.AllowedItems != null
                ? policy.RecipeFilter.AllowedItems.ToList()
                : new List<RecipeFilterItem>();
            bool partial = policy.RecipeFilter.ApplyMode == SurgeryApplyMode.PartialUpdate;
            List<Bill_Medical> existingBills = null;
            if (partial)
            {
                existingBills = new List<Bill_Medical>();
                for (int i = 0; i < billStack.Bills.Count; i++)
                {
                    if (billStack.Bills[i] is Bill_Medical medical && medical.recipe != null)
                    {
                        existingBills.Add(medical);
                    }
                }
            }
            if (policy.RecipeFilter.ApplyMode == SurgeryApplyMode.ReplaceAll)
            {
                billStack.Clear();
            }
            for (int i = 0; i < items.Count; i++)
            {
                RecipeFilterItem item = items[i];
                if (item == null || item.Recipe == null)
                {
                    continue;
                }
                if (item.Recipe.targetsBodyPart)
                {
                    List<BodyPartRecord> selectedParts = item.GetSelectedPartsWithRace(race);
                    if (selectedParts != null && selectedParts.Count > 0)
                    {
                        for (int j = 0; j < selectedParts.Count; j++)
                        {
                            BodyPartRecord part = selectedParts[j];
                            if (part != null && item.Recipe.AvailableOnNow(pawn, part)
                                && !ConsumeExistingBill(existingBills, item.Recipe, part))
                            {
                                HealthCardUtility.CreateSurgeryBill(pawn, item.Recipe, part);
                            }
                        }
                        continue;
                    }
                    IEnumerable<BodyPartRecord> partsToApply = item.Recipe.Worker.GetPartsToApplyOn(pawn, item.Recipe);
                    foreach (BodyPartRecord part in partsToApply)
                    {
                        if (part != null && item.Recipe.AvailableOnNow(pawn, part)
                            && !ConsumeExistingBill(existingBills, item.Recipe, part))
                        {
                            HealthCardUtility.CreateSurgeryBill(pawn, item.Recipe, part);
                        }
                    }
                }
                else if (!ConsumeExistingBill(existingBills, item.Recipe, null))
                {
                    HealthCardUtility.CreateSurgeryBill(pawn, item.Recipe, null);
                }
            }
        }

        private static bool ConsumeExistingBill(List<Bill_Medical> existingBills, RecipeDef recipe,
            BodyPartRecord part)
        {
            if (existingBills == null)
            {
                return false;
            }
            for (int i = 0; i < existingBills.Count; i++)
            {
                Bill_Medical bill = existingBills[i];
                if (!ReferenceEquals(bill.recipe, recipe))
                {
                    continue;
                }
                BodyPartRecord billPart = bill.Part;
                if (part == null || billPart == null)
                {
                    if (part != null || billPart != null)
                    {
                        continue;
                    }
                }
                else if (!ReferenceEquals(billPart, part)
                    && !(billPart.def == part.def && billPart.LabelCap == part.LabelCap))
                {
                    continue;
                }
                existingBills.RemoveAt(i);
                return true;
            }
            return false;
        }

        public void UpdatePawnsWithPolicy(SurgeryPolicy policy)
        {
            if (policy == null)
            {
                return;
            }
            List<Pawn> pawns = GetPawnsAssignedTo(policy);
            for (int i = 0; i < pawns.Count; i++)
            {
                UpdatePawnMedicalBills(pawns[i], policy);
            }
        }

        public void RefreshDirtyPolicies()
        {
            List<Pawn> allPawns = GetAllPawns().ToList();
            for (int i = 0; i < allPawns.Count; i++)
            {
                Pawn pawn = allPawns[i];
                if (!ShouldApplyPolicy(pawn))
                {
                    RemovePawnFromStorage(pawn);
                }
            }
            NonePolicy.RenamableLabel = "None".Translate();
            ClearPolicy.RenamableLabel = "PrisonerPanelRethemed.Surgery.ClearPolicy".Translate();
            List<SurgeryPolicy> dirty = GetAllSurgeryPolicy()
                .Where(policy => policy != null && policy.IsDirty)
                .ToList();
            for (int i = 0; i < dirty.Count; i++)
            {
                UpdatePawnsWithPolicy(dirty[i]);
                dirty[i].ClearDirty();
            }
        }

        public void ClearSurgeryPolicyForPawn(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            SetPolicyForPawn(pawn, ClearPolicy);
            pawn.health?.surgeryBills?.Clear();
        }

        public void RemovePawnFromStorage(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            RemovePawn(pawn);
            pawn.health?.surgeryBills?.Clear();
        }

        public bool IsNonePolicy(SurgeryPolicy policy)
        {
            return policy == null || policy == NonePolicy || policy.id == NonePolicy.id;
        }

        public bool IsNullPolicy(SurgeryPolicy policy)
        {
            return policy == null || policy.id == NonePolicy.id;
        }

        public bool IsClearPolicy(SurgeryPolicy policy)
        {
            return policy != null && policy.id == ClearPolicy.id;
        }

        public bool ShouldApplyPolicy(Pawn pawn)
        {
            if (pawn == null || !Find.Maps.Any(map => map.mapPawns.PrisonersOfColony.Contains(pawn)))
            {
                return false;
            }
            return pawn.IsPrisonerOfColony && !pawn.Dead && !pawn.Destroyed;
        }
    }
}
