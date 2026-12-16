using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed.UI
{
    /// <summary>
    /// Picks an icon for a surgery recipe from the game's real thing icons, falling back
    /// to Core Phosphor symbols when no suitable thing icon exists.
    /// </summary>
    internal static class SurgeryIcons
    {
        public static Texture RecipeIcon(RecipeDef recipe, BodyPartRecord part, out Color iconColor)
        {
            if (recipe == null)
            {
                return Symbol(null, null, out iconColor);
            }

            ThingDef def = recipe.ProducedThingDef;
            if (HasIcon(def))
            {
                return ThingIcon(def, out iconColor);
            }

            RecipeWorker worker = recipe.workerClass != null ? recipe.Worker : null;
            if (worker is Recipe_AdministerIngestible)
            {
                def = FirstFixedIngredient(recipe);
                if (HasIcon(def))
                {
                    return ThingIcon(def, out iconColor);
                }
            }
            else if (worker is Recipe_RemoveBodyPart)
            {
                def = part?.def?.spawnThingOnRemoved;
                if (HasIcon(def))
                {
                    return ThingIcon(def, out iconColor);
                }
            }
            else
            {
                def = recipe.UIIconThing;
                if (HasIcon(def))
                {
                    return ThingIcon(def, out iconColor);
                }
                if (recipe.UIIcon != null && recipe.UIIcon != BaseContent.BadTex)
                {
                    iconColor = Theme.TextBright;
                    return recipe.UIIcon;
                }
            }

            def = FirstWithIcon(recipe.addsHediff?.spawnThingOnRemoved,
                recipe.changesHediffLevel?.spawnThingOnRemoved,
                recipe.removesHediff?.spawnThingOnRemoved,
                part?.def?.spawnThingOnRemoved);
            if (def != null)
            {
                return ThingIcon(def, out iconColor);
            }

            if (recipe.descriptionHyperlinks != null)
            {
                for (int i = 0; i < recipe.descriptionHyperlinks.Count; i++)
                {
                    DefHyperlink hyperlink = recipe.descriptionHyperlinks[i];
                    ThingDef linkDef = hyperlink != null ? hyperlink.def as ThingDef : null;
                    if (HasIcon(linkDef))
                    {
                        return ThingIcon(linkDef, out iconColor);
                    }
                }
            }

            if (recipe.ingredients != null)
            {
                for (int i = 0; i < recipe.ingredients.Count; i++)
                {
                    IngredientCount ingredient = recipe.ingredients[i];
                    if (ingredient == null || ingredient.filter == null || !ingredient.IsFixedIngredient)
                    {
                        continue;
                    }
                    ThingDef ingredientDef = ingredient.FixedIngredient;
                    if (HasIcon(ingredientDef) && !ingredientDef.IsMedicine)
                    {
                        return ThingIcon(ingredientDef, out iconColor);
                    }
                }
            }

            return Symbol(recipe, worker, out iconColor);
        }

        private static Texture ThingIcon(ThingDef def, out Color iconColor)
        {
            iconColor = def.uiIconColor;
            return def.uiIcon;
        }

        private static Texture Symbol(RecipeDef recipe, RecipeWorker worker, out Color iconColor)
        {
            if (worker is Recipe_ExecuteByCut)
            {
                iconColor = Theme.HighlightRed;
                return CoreWidgets.Icon("skull");
            }
            if (worker is Recipe_RemoveBodyPart || worker is Recipe_RemoveHediff
                || (recipe != null && recipe.removesHediff != null))
            {
                iconColor = Theme.TextBright;
                return CoreWidgets.Icon("heart-break");
            }
            iconColor = Theme.HighlightBlue;
            return CoreWidgets.Icon("first-aid-kit");
        }

        private static ThingDef FirstFixedIngredient(RecipeDef recipe)
        {
            if (recipe == null || recipe.ingredients == null)
            {
                return null;
            }
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                IngredientCount ingredient = recipe.ingredients[i];
                if (ingredient == null || ingredient.filter == null || !ingredient.IsFixedIngredient)
                {
                    continue;
                }
                ThingDef def = ingredient.FixedIngredient;
                if (def != null)
                {
                    return def;
                }
            }
            return null;
        }

        private static ThingDef FirstWithIcon(params ThingDef[] defs)
        {
            if (defs == null)
            {
                return null;
            }
            for (int i = 0; i < defs.Length; i++)
            {
                if (HasIcon(defs[i]))
                {
                    return defs[i];
                }
            }
            return null;
        }

        private static bool HasIcon(ThingDef def)
        {
            return def != null && def.uiIcon != null && def.uiIcon != BaseContent.BadTex;
        }
    }
}
