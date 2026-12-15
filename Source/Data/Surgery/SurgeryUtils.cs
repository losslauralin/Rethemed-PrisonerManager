using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PrisonerPanelRethemed.Surgery
{
    public static class BodyPartUtils
    {
        public static IEnumerable<BodyPartRecord> GetAllHumanBodyParts()
        {
            BodyDef humanoidBody = BodyDefOf.Human;
            if (humanoidBody == null)
            {
                yield break;
            }
            foreach (BodyPartRecord part in humanoidBody.AllParts)
            {
                yield return part;
            }
        }

        public static IEnumerable<BodyPartRecord> GetAllBodyPartsForRace(ThingDef race)
        {
            if (race?.race?.body != null)
            {
                foreach (BodyPartRecord part in race.race.body.AllParts)
                {
                    yield return part;
                }
                yield break;
            }
            foreach (BodyPartRecord part in GetAllHumanBodyParts())
            {
                yield return part;
            }
        }

        public static bool IsUnremovable(BodyPartRecord part)
        {
            if (part == null)
            {
                return true;
            }
            return part == part.body?.corePart;
        }
    }

    public static class RaceUtils
    {
        public static IEnumerable<ThingDef> GetAllRaces()
        {
            ThingDef human = DefaultRace();
            string humanLabel = human?.label;
            BodyDef humanBody = human?.race?.body;
            return DefDatabase<ThingDef>.AllDefs.Where(def =>
            {
                if (def == null || def.race == null || !def.race.Humanlike)
                {
                    return false;
                }
                if (def.category != ThingCategory.Pawn)
                {
                    return false;
                }
                if (def.race.body == null)
                {
                    return false;
                }
                if (def == human)
                {
                    return true;
                }
                return humanBody == null
                    || def.race.body != humanBody
                    || string.IsNullOrEmpty(humanLabel)
                    || def.label != humanLabel;
            });
        }

        public static ThingDef GetRaceFromPawn(Pawn pawn)
        {
            return pawn?.def;
        }

        public static ThingDef DefaultRace()
        {
            return DefDatabase<ThingDef>.GetNamedSilentFail("Human");
        }

        public static bool IsRaceMatch(ThingDef race1, ThingDef race2)
        {
            return race1 == race2;
        }
    }
}
