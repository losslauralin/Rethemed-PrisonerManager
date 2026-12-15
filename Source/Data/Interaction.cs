using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PrisonerPanelRethemed.Interaction
{
    public enum PrisonerInteractionSettingMode
    {
        EqualTreatment,
        ByRace,
        ByGender,
        ByRaceAndGender
    }

    public static class PrisonerInteractionSettingModeExtensions
    {
        public static string Label(this PrisonerInteractionSettingMode mode)
        {
            switch (mode)
            {
                case PrisonerInteractionSettingMode.EqualTreatment:
                    return "PrisonerPanelRethemed.Interaction.Mode.EqualTreatment".Translate();
                case PrisonerInteractionSettingMode.ByRace:
                    return "PrisonerPanelRethemed.Interaction.Mode.ByRace".Translate();
                case PrisonerInteractionSettingMode.ByGender:
                    return "PrisonerPanelRethemed.Interaction.Mode.ByGender".Translate();
                case PrisonerInteractionSettingMode.ByRaceAndGender:
                    return "PrisonerPanelRethemed.Interaction.Mode.ByRaceAndGender".Translate();
                default:
                    return mode.ToString().CapitalizeFirst();
            }
        }

        public static string Tip(this PrisonerInteractionSettingMode mode)
        {
            switch (mode)
            {
                case PrisonerInteractionSettingMode.EqualTreatment:
                    return "PrisonerPanelRethemed.Interaction.Mode.EqualTreatment.Tip".Translate();
                case PrisonerInteractionSettingMode.ByRace:
                    return "PrisonerPanelRethemed.Interaction.Mode.ByRace.Tip".Translate();
                case PrisonerInteractionSettingMode.ByGender:
                    return "PrisonerPanelRethemed.Interaction.Mode.ByGender.Tip".Translate();
                case PrisonerInteractionSettingMode.ByRaceAndGender:
                    return "PrisonerPanelRethemed.Interaction.Mode.ByRaceAndGender.Tip".Translate();
                default:
                    return string.Empty;
            }
        }
    }

    public class RaceGenderInteractionMode : IExposable
    {
        public ThingDef Race;
        public Gender Gender;
        public PrisonerInteractionModeDef Mode;

        public void ExposeData()
        {
            Scribe_Defs.Look(ref Race, "race");
            Scribe_Values.Look(ref Gender, "gender", Gender.Male);
            Scribe_Defs.Look(ref Mode, "mode");
        }
    }

    /// <summary>按种族/性别配置的囚犯互动默认设置（随存档保存）。</summary>
    public class InteractionSettingStorage : GameComponent
    {
        private int _dataVersion = 1;
        private PrisonerInteractionSettingMode _currentMode = PrisonerInteractionSettingMode.EqualTreatment;
        private PrisonerInteractionModeDef _defaultInteractionMode;
        private Dictionary<ThingDef, PrisonerInteractionModeDef> _raceInteractionModes = new Dictionary<ThingDef, PrisonerInteractionModeDef>();
        private Dictionary<Gender, PrisonerInteractionModeDef> _genderInteractionModes = new Dictionary<Gender, PrisonerInteractionModeDef>();
        private List<RaceGenderInteractionMode> _raceGenderInteractionModesList = new List<RaceGenderInteractionMode>();
        private Dictionary<ThingDef, Dictionary<Gender, PrisonerInteractionModeDef>> _raceGenderCache;

        public static InteractionSettingStorage Instance { get; private set; }

        public InteractionSettingStorage()
        {
        }

        public InteractionSettingStorage(Game game)
        {
            Instance = this;
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref _dataVersion, "dataVersion", 1);
            Scribe_Values.Look(ref _currentMode, "currentMode", PrisonerInteractionSettingMode.EqualTreatment);
            Scribe_Defs.Look(ref _defaultInteractionMode, "defaultInteractionMode");
            Scribe_Collections.Look(ref _raceInteractionModes, "raceInteractionModes", LookMode.Def, LookMode.Def);
            Scribe_Collections.Look(ref _genderInteractionModes, "genderInteractionModes", LookMode.Value, LookMode.Def);
            Scribe_Collections.Look(ref _raceGenderInteractionModesList, "raceGenderInteractionModes", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (_raceInteractionModes == null)
                {
                    _raceInteractionModes = new Dictionary<ThingDef, PrisonerInteractionModeDef>();
                }
                if (_genderInteractionModes == null)
                {
                    _genderInteractionModes = new Dictionary<Gender, PrisonerInteractionModeDef>();
                }
                if (_raceGenderInteractionModesList == null)
                {
                    _raceGenderInteractionModesList = new List<RaceGenderInteractionMode>();
                }
                _raceGenderCache = null;
            }
        }

        public PrisonerInteractionSettingMode GetCurrentMode()
        {
            return _currentMode;
        }

        public void SetCurrentMode(PrisonerInteractionSettingMode mode)
        {
            _currentMode = mode;
        }

        public PrisonerInteractionModeDef GetDefaultInteractionMode()
        {
            return _defaultInteractionMode;
        }

        public void SetDefaultInteractionMode(PrisonerInteractionModeDef mode)
        {
            _defaultInteractionMode = mode;
        }

        public PrisonerInteractionModeDef GetRaceInteractionMode(ThingDef race)
        {
            if (race != null && _raceInteractionModes != null && _raceInteractionModes.TryGetValue(race, out PrisonerInteractionModeDef mode))
            {
                return mode;
            }
            return null;
        }

        public void SetRaceInteractionMode(ThingDef race, PrisonerInteractionModeDef mode)
        {
            if (race == null)
            {
                return;
            }
            if (_raceInteractionModes == null)
            {
                _raceInteractionModes = new Dictionary<ThingDef, PrisonerInteractionModeDef>();
            }
            _raceInteractionModes[race] = mode;
        }

        public Dictionary<ThingDef, PrisonerInteractionModeDef> GetAllRaceInteractionModes()
        {
            if (_raceInteractionModes == null)
            {
                _raceInteractionModes = new Dictionary<ThingDef, PrisonerInteractionModeDef>();
            }
            return _raceInteractionModes;
        }

        public PrisonerInteractionModeDef GetGenderInteractionMode(Gender gender)
        {
            if (_genderInteractionModes != null && _genderInteractionModes.TryGetValue(gender, out PrisonerInteractionModeDef mode))
            {
                return mode;
            }
            return null;
        }

        public void SetGenderInteractionMode(Gender gender, PrisonerInteractionModeDef mode)
        {
            if (_genderInteractionModes == null)
            {
                _genderInteractionModes = new Dictionary<Gender, PrisonerInteractionModeDef>();
            }
            _genderInteractionModes[gender] = mode;
        }

        public Dictionary<Gender, PrisonerInteractionModeDef> GetAllGenderInteractionModes()
        {
            if (_genderInteractionModes == null)
            {
                _genderInteractionModes = new Dictionary<Gender, PrisonerInteractionModeDef>();
            }
            return _genderInteractionModes;
        }

        private void BuildRaceGenderCache()
        {
            if (_raceGenderCache != null)
            {
                return;
            }
            _raceGenderCache = new Dictionary<ThingDef, Dictionary<Gender, PrisonerInteractionModeDef>>();
            if (_raceGenderInteractionModesList == null)
            {
                _raceGenderInteractionModesList = new List<RaceGenderInteractionMode>();
            }
            for (int i = 0; i < _raceGenderInteractionModesList.Count; i++)
            {
                RaceGenderInteractionMode entry = _raceGenderInteractionModesList[i];
                if (entry == null || entry.Race == null)
                {
                    continue;
                }
                if (!_raceGenderCache.TryGetValue(entry.Race, out Dictionary<Gender, PrisonerInteractionModeDef> byGender))
                {
                    byGender = new Dictionary<Gender, PrisonerInteractionModeDef>();
                    _raceGenderCache[entry.Race] = byGender;
                }
                byGender[entry.Gender] = entry.Mode;
            }
        }

        public PrisonerInteractionModeDef GetRaceGenderInteractionMode(ThingDef race, Gender gender)
        {
            BuildRaceGenderCache();
            if (race != null
                && _raceGenderCache.TryGetValue(race, out Dictionary<Gender, PrisonerInteractionModeDef> byGender)
                && byGender.TryGetValue(gender, out PrisonerInteractionModeDef mode))
            {
                return mode;
            }
            return null;
        }

        public void SetRaceGenderInteractionMode(ThingDef race, Gender gender, PrisonerInteractionModeDef mode)
        {
            if (race == null)
            {
                return;
            }
            _raceGenderCache = null;
            if (_raceGenderInteractionModesList == null)
            {
                _raceGenderInteractionModesList = new List<RaceGenderInteractionMode>();
            }
            int index = _raceGenderInteractionModesList.FindIndex(entry =>
                entry != null && entry.Race == race && entry.Gender == gender);
            if (index >= 0)
            {
                _raceGenderInteractionModesList[index].Mode = mode;
                return;
            }
            _raceGenderInteractionModesList.Add(new RaceGenderInteractionMode
            {
                Race = race,
                Gender = gender,
                Mode = mode
            });
        }

        public Dictionary<ThingDef, Dictionary<Gender, PrisonerInteractionModeDef>> GetAllRaceGenderInteractionModes()
        {
            BuildRaceGenderCache();
            return _raceGenderCache;
        }

        public PrisonerInteractionModeDef GetInteractionModeForPawn(Pawn pawn)
        {
            if (pawn == null || pawn.guest == null)
            {
                return null;
            }
            switch (_currentMode)
            {
                case PrisonerInteractionSettingMode.ByRace:
                    return GetRaceInteractionMode(pawn.def);
                case PrisonerInteractionSettingMode.ByGender:
                    return GetGenderInteractionMode(pawn.gender);
                case PrisonerInteractionSettingMode.ByRaceAndGender:
                    return GetRaceGenderInteractionMode(pawn.def, pawn.gender);
                case PrisonerInteractionSettingMode.EqualTreatment:
                default:
                    return _defaultInteractionMode;
            }
        }

        public void SetPrisonerInteractionModeForPawn(Pawn pawn)
        {
            if (pawn == null || pawn.guest == null)
            {
                return;
            }
            PrisonerInteractionModeDef mode = GetInteractionModeForPawn(pawn);
            if (mode != null && PrisonerInteractionUtils.CanUse(pawn, mode))
            {
                pawn.guest.SetExclusiveInteraction(mode);
                PrisonerInteractionUtils.InteractionModeChanged(mode, pawn);
            }
        }
    }

    /// <summary>囚犯互动模式的可用性判断与变更副作用（移植原版 PrisonerInteractionUtils）。</summary>
    public static class PrisonerInteractionUtils
    {
        public static bool ColonyHasAnyBloodfeeder(Map map)
        {
            if (!ModsConfig.BiotechActive || map == null)
            {
                return false;
            }
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                if (pawn != null && pawn.IsBloodfeeder())
                {
                    return true;
                }
            }
            return false;
        }

        public static bool CanUse(Pawn pawn, PrisonerInteractionModeDef mode)
        {
            if (pawn == null || pawn.guest == null || mode == null)
            {
                return false;
            }
            if (!pawn.guest.Recruitable && mode.hideIfNotRecruitable)
            {
                return false;
            }
            if (pawn.IsWildMan() && !mode.allowOnWildMan)
            {
                return false;
            }
            if (mode.hideIfNoBloodfeeders && pawn.MapHeld != null && !ColonyHasAnyBloodfeeder(pawn.MapHeld))
            {
                return false;
            }
            if (mode.hideOnHemogenicPawns
                && ModsConfig.BiotechActive
                && pawn.genes != null
                && pawn.genes.HasActiveGene(GeneDefOf.Hemogenic))
            {
                return false;
            }
            if (!mode.allowInClassicIdeoMode && Find.IdeoManager.classicMode)
            {
                return false;
            }
            if (ModsConfig.AnomalyActive)
            {
                if (mode.hideIfNotStudiableAsPrisoner && !IsStudiable(pawn))
                {
                    return false;
                }
                if (mode.hideIfGrayFleshNotAppeared && !Find.Anomaly.hasSeenGrayFlesh)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsStudiable(Pawn pawn)
        {
            if (!ModsConfig.AnomalyActive)
            {
                return false;
            }
            if (!pawn.TryGetComp<CompStudiable>(out CompStudiable comp) || !comp.EverStudiable())
            {
                return false;
            }
            return pawn.kindDef != null && pawn.kindDef.studiableAsPrisoner && !pawn.everLostEgo;
        }

        public static void InteractionModeChanged(PrisonerInteractionModeDef newMode, Pawn pawn)
        {
            if (newMode == null || pawn == null || pawn.guest == null)
            {
                return;
            }
            if (newMode == PrisonerInteractionModeDefOf.Enslave
                && pawn.MapHeld != null
                && !ColonyHasAnyWardenCapableOfEnslavement(pawn.MapHeld))
            {
                Messages.Message("MessageNoWardenCapableOfEnslavement".Translate(), pawn,
                    MessageTypeDefOf.CautionInput, historical: false);
            }
            if (newMode == PrisonerInteractionModeDefOf.Convert && pawn.guest.ideoForConversion == null)
            {
                pawn.guest.ideoForConversion = Faction.OfPlayer.ideos?.PrimaryIdeo;
            }
            if (newMode == PrisonerInteractionModeDefOf.Execution
                && pawn.MapHeld != null
                && !ColonyHasAnyWardenCapableOfViolence(pawn.MapHeld))
            {
                Messages.Message("MessageCantDoExecutionBecauseNoWardenCapableOfViolence".Translate(), pawn,
                    MessageTypeDefOf.CautionInput, historical: false);
            }
        }

        private static bool ColonyHasAnyWardenCapableOfEnslavement(Map map)
        {
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                if (pawn != null
                    && pawn.workSettings != null
                    && pawn.workSettings.WorkIsActive(WorkTypeDefOf.Warden)
                    && new HistoryEvent(HistoryEventDefOf.EnslavedPrisoner, pawn.Named(HistoryEventArgsNames.Doer)).DoerWillingToDo())
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ColonyHasAnyWardenCapableOfViolence(Map map)
        {
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                if (pawn != null
                    && pawn.workSettings != null
                    && pawn.workSettings.WorkIsActive(WorkTypeDefOf.Warden)
                    && !pawn.WorkTagIsDisabled(WorkTags.Violent))
                {
                    return true;
                }
            }
            return false;
        }

        public static List<PrisonerInteractionModeDef> ExclusiveModesFor(Pawn pawn)
        {
            if (pawn == null)
            {
                return new List<PrisonerInteractionModeDef>();
            }
            return DefDatabase<PrisonerInteractionModeDef>.AllDefsListForReading
                .Where(mode => mode != null && !mode.isNonExclusiveInteraction && CanUse(pawn, mode))
                .OrderBy(mode => mode.listOrder)
                .ToList();
        }

        public static List<PrisonerInteractionModeDef> OngoingModesFor(Pawn pawn)
        {
            if (pawn == null)
            {
                return new List<PrisonerInteractionModeDef>();
            }
            return DefDatabase<PrisonerInteractionModeDef>.AllDefsListForReading
                .Where(mode => mode != null && mode.isNonExclusiveInteraction && CanUse(pawn, mode))
                .OrderBy(mode => mode.listOrder)
                .ToList();
        }

        public static bool IsOngoing(Pawn pawn, PrisonerInteractionModeDef mode)
        {
            if (pawn == null || pawn.guest == null || mode == null)
            {
                return false;
            }
            return pawn.guest.IsInteractionEnabled(mode);
        }
    }
}
