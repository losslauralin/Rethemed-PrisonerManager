using System;
using System.Collections.Generic;
using PrisonerPanelRethemed.Surgery;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed.UI
{
    /// <summary>
    /// Core 1.40.2 has ChoiceMenu but no ThemedMenu wrapper. Inspector Tabs keeps its own
    /// wrapper over ChoiceMenu; this is the same idea for our surgery menus.
    /// </summary>
    internal sealed class ThemedMenuOption
    {
        public string label;
        public Texture icon;
        public Color? iconColor;
        public Action action;
        public bool selected;
    }

    internal static class ThemedMenu
    {
        public static Window For(string title, List<ThemedMenuOption> options)
        {
            List<ChoiceItem> items = new List<ChoiceItem>();
            if (options != null)
            {
                for (int i = 0; i < options.Count; i++)
                {
                    ThemedMenuOption option = options[i];
                    if (option == null)
                    {
                        continue;
                    }
                    items.Add(new ChoiceItem
                    {
                        label = option.label,
                        icon = option.icon,
                        accent = option.iconColor ?? Theme.HighlightBlue,
                        on = option.selected,
                        action = option.action,
                        enabled = option.action != null,
                        search = option.label
                    });
                }
            }
            ChoiceSection section = new ChoiceSection();
            section.items = items;
            List<ChoiceSection> sections = new List<ChoiceSection> { section };
            ChoiceMenu menu = new ChoiceMenu(title, CoreWidgets.HeaderTex, () => sections, null, null);
            menu.SearchFrom = 13;
            menu.ShowFound = true;
            menu.CloseWhenAway = true;
            return menu;
        }
    }

    internal static class SurgeryOperationList
    {
        public const string BodyPartSymbol = "@";
        public const string ModSymbol = "#";

        public static int CountSelected(RecipeFilter filter, SurgeryCandidate entry, ThingDef race)
        {
            if (filter == null || entry == null || entry.Recipe == null || filter.AllowedItems == null)
            {
                return 0;
            }
            int count = 0;
            for (int i = 0; i < filter.AllowedItems.Count; i++)
            {
                RecipeFilterItem item = filter.AllowedItems[i];
                if (item == null || item.Recipe != entry.Recipe)
                {
                    continue;
                }
                if (entry.Part == null)
                {
                    count++;
                    continue;
                }
                List<BodyPartRecord> selected = item.GetSelectedPartsWithRace(race);
                if (selected == null)
                {
                    continue;
                }
                for (int j = 0; j < selected.Count; j++)
                {
                    BodyPartRecord part = selected[j];
                    if (part == null)
                    {
                        continue;
                    }
                    if (ReferenceEquals(part, entry.Part))
                    {
                        count++;
                    }
                    else if (part.def == entry.Part.def && part.LabelCap == entry.Part.LabelCap)
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        public static bool IsSelectedItemValid(RecipeFilterItem item, ThingDef race, out List<BodyPartRecord> parts)
        {
            parts = null;
            if (item == null || item.Recipe == null)
            {
                return false;
            }
            if (item.Recipe.defName == "RemoveBodyPart")
            {
                parts = item.GetSelectedPartsWithRace(race);
                return parts != null && parts.Count > 0;
            }
            if (item.Recipe.targetsBodyPart
                && item.SelectedPartDefs != null
                && item.SelectedPartDefs.Count > 0)
            {
                parts = item.GetSelectedPartsWithRace(race);
                return parts != null && parts.Count > 0;
            }
            return true;
        }

        public static bool MatchesSearch(SurgeryCandidate entry, string searchText)
        {
            if (entry == null)
            {
                return false;
            }
            string text = (searchText ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return true;
            }
            if (text.StartsWith(BodyPartSymbol, StringComparison.Ordinal))
            {
                string query = text.Substring(1).Trim();
                if (query.Length == 0)
                {
                    return true;
                }
                return !string.IsNullOrEmpty(entry.PartLabel)
                    && entry.PartLabel.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            if (text.StartsWith(ModSymbol, StringComparison.Ordinal))
            {
                string query = text.Substring(1).Trim();
                if (query.Length == 0)
                {
                    return true;
                }
                return !string.IsNullOrEmpty(entry.ModName)
                    && entry.ModName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            return !string.IsNullOrEmpty(entry.SearchText)
                && entry.SearchText.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool MatchesFilters(SurgeryCandidate entry, string searchText, string modFilter, BodyPartDef partFilter)
        {
            if (entry == null)
            {
                return false;
            }
            if (modFilter != null && !string.Equals(entry.ModName ?? string.Empty, modFilter, StringComparison.Ordinal))
            {
                return false;
            }
            if (partFilter != null && (entry.Part == null || entry.Part.def != partFilter))
            {
                return false;
            }
            return MatchesSearch(entry, searchText);
        }

        public static List<string> CollectModNames(List<SurgeryCandidate> entries)
        {
            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>();
            if (entries == null)
            {
                return result;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                SurgeryCandidate entry = entries[i];
                if (entry == null)
                {
                    continue;
                }
                string modName = entry.ModName ?? string.Empty;
                if (seen.Add(modName))
                {
                    result.Add(modName);
                }
            }
            return result;
        }

        public static List<BodyPartDef> CollectPartDefs(ThingDef race)
        {
            List<BodyPartDef> result = new List<BodyPartDef>();
            HashSet<BodyPartDef> seen = new HashSet<BodyPartDef>();
            foreach (BodyPartRecord part in BodyPartUtils.GetAllBodyPartsForRace(race))
            {
                if (part == null || part.def == null)
                {
                    continue;
                }
                if (seen.Add(part.def))
                {
                    result.Add(part.def);
                }
            }
            return result;
        }

        public static string SelectedPartsLabel(List<BodyPartRecord> parts)
        {
            if (parts == null || parts.Count == 0)
            {
                return null;
            }
            string label = null;
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPartRecord part = parts[i];
                if (part == null)
                {
                    continue;
                }
                if (label == null)
                {
                    label = part.LabelCap;
                }
                else
                {
                    label = label + ", " + part.LabelCap;
                }
            }
            return label;
        }
    }
}
