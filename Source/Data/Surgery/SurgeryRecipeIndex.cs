using System.Collections.Generic;
using System.Linq;
using Verse;

namespace PrisonerPanelRethemed.Surgery
{
    /// <summary>手术配方选择列表里的一行（配方 + 可选的具体部位）。</summary>
    public sealed class SurgeryOptionEntry
    {
        public RecipeDef Recipe;
        public BodyPartRecord Part;
        public string Label;
        public string PartLabel;
        public string ModName;
        public string SearchText;
    }

    /// <summary>按种族构建可选手术配方列表（规则移植原版 RecipeFilterUI）。</summary>
    public static class SurgeryRecipeIndex
    {
        public static List<SurgeryOptionEntry> Build(ThingDef race)
        {
            List<SurgeryOptionEntry> result = new List<SurgeryOptionEntry>();
            List<BodyPartRecord> allParts = BodyPartUtils.GetAllBodyPartsForRace(race).ToList();
            foreach (RecipeDef recipe in SurgeryPolicyStorage.AllRecipes)
            {
                if (recipe == null)
                {
                    continue;
                }
                if (recipe.defName == "RemoveBodyPart")
                {
                    foreach (BodyPartRecord part in allParts)
                    {
                        if (!BodyPartUtils.IsUnremovable(part))
                        {
                            result.Add(CreateEntry(recipe, part));
                        }
                    }
                    continue;
                }
                bool hasFixedParts = recipe.appliedOnFixedBodyParts != null && recipe.appliedOnFixedBodyParts.Count > 0;
                bool hasFixedGroups = recipe.appliedOnFixedBodyPartGroups != null && recipe.appliedOnFixedBodyPartGroups.Count > 0;
                if (recipe.targetsBodyPart && (hasFixedParts || hasFixedGroups))
                {
                    foreach (BodyPartRecord part in allParts)
                    {
                        if (IsPartValidForRecipe(recipe, part))
                        {
                            result.Add(CreateEntry(recipe, part));
                        }
                    }
                }
                else
                {
                    result.Add(CreateEntry(recipe, null));
                }
            }
            return result;
        }

        public static bool IsPartValidForRecipe(RecipeDef recipe, BodyPartRecord part)
        {
            if (recipe == null || part == null || part.def == null)
            {
                return false;
            }
            if (recipe.appliedOnFixedBodyParts != null && recipe.appliedOnFixedBodyParts.Contains(part.def))
            {
                return true;
            }
            if (recipe.appliedOnFixedBodyPartGroups != null && part.groups != null)
            {
                for (int i = 0; i < recipe.appliedOnFixedBodyPartGroups.Count; i++)
                {
                    BodyPartGroupDef group = recipe.appliedOnFixedBodyPartGroups[i];
                    if (group != null && part.groups.Contains(group))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static string DisplayLabel(RecipeFilterItem item, ThingDef race)
        {
            if (item == null || item.Recipe == null)
            {
                return null;
            }
            List<BodyPartRecord> selectedParts = item.GetSelectedPartsWithRace(race);
            if (item.Recipe.targetsBodyPart && selectedParts != null && selectedParts.Count > 0)
            {
                BodyPartRecord part = selectedParts.FirstOrDefault(record => record != null);
                if (part != null)
                {
                    string partLabel = !string.IsNullOrEmpty(part.customLabel)
                        ? part.customLabel
                        : (part.def != null ? part.def.label : string.Empty);
                    return item.Recipe.LabelCap + "(" + partLabel + ")";
                }
            }
            return item.Recipe.LabelCap;
        }

        private static SurgeryOptionEntry CreateEntry(RecipeDef recipe, BodyPartRecord part)
        {
            string label = recipe.LabelCap;
            string partLabel = part != null ? part.LabelCap : string.Empty;
            string modName = recipe.modContentPack != null ? recipe.modContentPack.Name : string.Empty;
            string defName = recipe.defName ?? string.Empty;
            return new SurgeryOptionEntry
            {
                Recipe = recipe,
                Part = part,
                Label = label,
                PartLabel = partLabel,
                ModName = modName,
                SearchText = (label + partLabel + modName + defName).ToLowerInvariant()
            };
        }
    }
}
