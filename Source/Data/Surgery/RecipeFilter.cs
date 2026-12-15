using System.Collections.Generic;
using System.Linq;
using Verse;

namespace PrisonerPanelRethemed.Surgery
{
    /// <summary>单个手术配方（可带具体部位）的选择项。</summary>
    public class RecipeFilterItem : IExposable
    {
        private RecipeDef _recipe;
        private List<BodyPartDef> _selectedPartDefs;
        private List<string> _selectedPartDefNames;
        private List<string> _selectedPartLabels;

        public RecipeDef Recipe
        {
            get => _recipe;
            set => _recipe = value;
        }

        public string recipeDefName;

        public List<BodyPartDef> SelectedPartDefs
        {
            get => _selectedPartDefs;
            set => _selectedPartDefs = value;
        }

        public List<string> SelectedPartDefNames => _selectedPartDefNames;

        public List<string> SelectedPartLabels => _selectedPartLabels;

        public bool IsBodyPartOperation => Recipe != null && Recipe.defName == "RemoveBodyPart";

        public void SetSelectedPartData(List<BodyPartDef> defs, List<string> defNames, List<string> labels)
        {
            _selectedPartDefs = defs;
            _selectedPartDefNames = defNames;
            _selectedPartLabels = labels;
        }

        public List<BodyPartRecord> GetSelectedPartsWithRace(ThingDef race)
        {
            List<BodyPartRecord> result = new List<BodyPartRecord>();
            if (_selectedPartDefs == null || _selectedPartDefs.Count == 0)
            {
                return result;
            }
            List<BodyPartRecord> allParts = BodyPartUtils.GetAllBodyPartsForRace(race).ToList();
            if (_selectedPartLabels == null)
            {
                for (int i = 0; i < _selectedPartDefs.Count; i++)
                {
                    BodyPartDef def = _selectedPartDefs[i];
                    if (def == null)
                    {
                        continue;
                    }
                    BodyPartRecord record = allParts.FirstOrDefault(r => r.def == def);
                    if (record != null)
                    {
                        result.Add(record);
                    }
                }
                return result;
            }
            for (int i = 0; i < _selectedPartDefs.Count; i++)
            {
                if (_selectedPartDefs[i] == null || i >= _selectedPartLabels.Count)
                {
                    continue;
                }
                BodyPartDef partDef = _selectedPartDefs[i];
                string partLabel = _selectedPartLabels[i];
                BodyPartRecord record = allParts.FirstOrDefault(r => r.def == partDef && r.LabelCap == partLabel);
                if (record == null)
                {
                    record = allParts.FirstOrDefault(r => r.def == partDef);
                }
                if (record != null)
                {
                    result.Add(record);
                }
            }
            return result;
        }

        public void SetSelectedParts(List<BodyPartRecord> parts)
        {
            if (parts == null)
            {
                _selectedPartDefs = new List<BodyPartDef>();
                _selectedPartDefNames = new List<string>();
                _selectedPartLabels = new List<string>();
                return;
            }
            _selectedPartDefs = parts.Select(record => record.def).ToList();
            _selectedPartDefNames = parts.Select(record => record.def?.defName).ToList();
            _selectedPartLabels = parts.Select(record => record.LabelCap).ToList();
        }

        public void RepairDefs()
        {
            if (_recipe == null && !recipeDefName.NullOrEmpty())
            {
                _recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(recipeDefName);
            }
            if (_selectedPartDefs == null && _selectedPartDefNames != null)
            {
                _selectedPartDefs = _selectedPartDefNames
                    .Select(name => name.NullOrEmpty() ? null : DefDatabase<BodyPartDef>.GetNamedSilentFail(name))
                    .ToList();
            }
            else if (_selectedPartDefs != null && _selectedPartDefNames != null)
            {
                for (int i = 0; i < _selectedPartDefs.Count && i < _selectedPartDefNames.Count; i++)
                {
                    if (_selectedPartDefs[i] == null && !_selectedPartDefNames[i].NullOrEmpty())
                    {
                        _selectedPartDefs[i] = DefDatabase<BodyPartDef>.GetNamedSilentFail(_selectedPartDefNames[i]);
                    }
                }
            }
        }

        public RecipeFilterItem Clone()
        {
            return new RecipeFilterItem
            {
                Recipe = _recipe,
                recipeDefName = recipeDefName,
                _selectedPartDefs = _selectedPartDefs != null ? new List<BodyPartDef>(_selectedPartDefs) : null,
                _selectedPartDefNames = _selectedPartDefNames != null ? new List<string>(_selectedPartDefNames) : null,
                _selectedPartLabels = _selectedPartLabels != null ? new List<string>(_selectedPartLabels) : null
            };
        }

        public void ExposeData()
        {
            Scribe_Defs.Look(ref _recipe, "Recipe");
            Scribe_Values.Look(ref recipeDefName, "recipeDefName");
            Scribe_Collections.Look(ref _selectedPartDefs, "SelectedPartDefs", LookMode.Def);
            Scribe_Collections.Look(ref _selectedPartDefNames, "SelectedPartDefNames", LookMode.Value);
            Scribe_Collections.Look(ref _selectedPartLabels, "SelectedPartLabels", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                if (_recipe != null)
                {
                    recipeDefName = _recipe.defName;
                }
                if (_selectedPartDefs != null)
                {
                    _selectedPartDefNames = _selectedPartDefs.Select(def => def?.defName).ToList();
                }
            }
        }
    }

    /// <summary>一个手术方案的配方过滤器：应用模式、种族与已选配方/部位。</summary>
    public class RecipeFilter : IExposable
    {
        private List<RecipeFilterItem> _allowedItems = new List<RecipeFilterItem>();

        public SurgeryApplyMode ApplyMode = SurgeryApplyMode.ReplaceAll;
        public ThingDef Race;
        public string raceDefName;

        public List<RecipeFilterItem> AllowedItems => _allowedItems;

        public RecipeFilter()
        {
            Race = RaceUtils.DefaultRace();
        }

        public RecipeFilter(List<RecipeFilterItem> allowedItems)
        {
            _allowedItems = allowedItems ?? new List<RecipeFilterItem>();
            ApplyMode = SurgeryApplyMode.ReplaceAll;
            Race = RaceUtils.DefaultRace();
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref ApplyMode, "ApplyMode", SurgeryApplyMode.ReplaceAll);
            Scribe_Defs.Look(ref Race, "Race");
            Scribe_Values.Look(ref raceDefName, "raceDefName");
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                if (Race != null)
                {
                    raceDefName = Race.defName;
                }
                _allowedItems = _allowedItems
                    .Where(item => item != null && item.Recipe != null)
                    .ToList();
                Scribe_Collections.Look(ref _allowedItems, "AllowedItems", LookMode.Deep);
                return;
            }

            Scribe_Collections.Look(ref _allowedItems, "AllowedItems", LookMode.Deep);
            if (_allowedItems == null)
            {
                _allowedItems = new List<RecipeFilterItem>();
            }
            else
            {
                _allowedItems = _allowedItems.Where(item => item != null && item.Recipe != null).ToList();
            }
            if (Race == null && !raceDefName.NullOrEmpty())
            {
                Race = DefDatabase<ThingDef>.GetNamedSilentFail(raceDefName);
            }
            if (Race == null)
            {
                Race = RaceUtils.DefaultRace();
            }
            if (Race != null && !RaceUtils.GetAllRaces().Contains(Race))
            {
                Race = RaceUtils.DefaultRace();
                _allowedItems = new List<RecipeFilterItem>();
            }
        }

        public void AddItemDirect(RecipeFilterItem item)
        {
            if (item == null)
            {
                return;
            }
            if (_allowedItems == null)
            {
                _allowedItems = new List<RecipeFilterItem>();
            }
            _allowedItems.Add(item);
        }

        public void AddItem(RecipeFilterItem item)
        {
            AddItemDirect(item);
        }

        public void FilterItemsForRace(ThingDef race)
        {
            if (_allowedItems == null)
            {
                return;
            }
            _allowedItems.RemoveAll(item =>
            {
                if (item?.Recipe == null)
                {
                    return true;
                }
                if (!item.Recipe.targetsBodyPart)
                {
                    return false;
                }
                List<BodyPartRecord> selected = item.GetSelectedPartsWithRace(race);
                return selected == null || selected.Count == 0;
            });
        }

        public void RemoveItem(RecipeFilterItem item)
        {
            if (item != null)
            {
                _allowedItems?.Remove(item);
            }
        }

        public void ClearItems()
        {
            if (_allowedItems == null)
            {
                _allowedItems = new List<RecipeFilterItem>();
            }
            _allowedItems.Clear();
        }

        public RecipeFilter Clone()
        {
            return new RecipeFilter
            {
                ApplyMode = ApplyMode,
                Race = Race,
                raceDefName = raceDefName,
                _allowedItems = _allowedItems != null
                    ? _allowedItems.Where(item => item != null).Select(item => item.Clone()).ToList()
                    : new List<RecipeFilterItem>()
            };
        }

        public int RepairCopy(out bool raceMissing)
        {
            raceMissing = false;
            if (Race == null && !raceDefName.NullOrEmpty())
            {
                Race = DefDatabase<ThingDef>.GetNamedSilentFail(raceDefName);
            }
            if (Race == null)
            {
                Race = RaceUtils.DefaultRace();
                raceMissing = true;
            }
            if (_allowedItems == null)
            {
                _allowedItems = new List<RecipeFilterItem>();
                return 0;
            }
            int missing = 0;
            List<RecipeFilterItem> repaired = new List<RecipeFilterItem>();
            for (int i = 0; i < _allowedItems.Count; i++)
            {
                RecipeFilterItem item = _allowedItems[i];
                if (item == null)
                {
                    missing++;
                    continue;
                }
                item.RepairDefs();
                if (item.Recipe == null)
                {
                    missing++;
                }
                else
                {
                    repaired.Add(item);
                }
            }
            _allowedItems = repaired;
            return missing;
        }
    }
}
