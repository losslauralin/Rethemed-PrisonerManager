using Verse;

namespace PrisonerPanelRethemed.Surgery
{
    public enum SurgeryApplyMode
    {
        ReplaceAll,
        Append,
        PartialUpdate
    }

    public static class SurgeryApplyModeExtensions
    {
        public static string Label(this SurgeryApplyMode mode)
        {
            switch (mode)
            {
                case SurgeryApplyMode.ReplaceAll:
                    return "PrisonerPanelRethemed.SurgeryApplyMode.ReplaceAll.Label".Translate();
                case SurgeryApplyMode.Append:
                    return "PrisonerPanelRethemed.SurgeryApplyMode.Append.Label".Translate();
                case SurgeryApplyMode.PartialUpdate:
                    return "PrisonerPanelRethemed.SurgeryApplyMode.PartialUpdate.Label".Translate();
                default:
                    return mode.ToString().CapitalizeFirst();
            }
        }

        public static string Tip(this SurgeryApplyMode mode)
        {
            switch (mode)
            {
                case SurgeryApplyMode.ReplaceAll:
                    return "PrisonerPanelRethemed.SurgeryApplyMode.ReplaceAll.Tip".Translate();
                case SurgeryApplyMode.Append:
                    return "PrisonerPanelRethemed.SurgeryApplyMode.Append.Tip".Translate();
                case SurgeryApplyMode.PartialUpdate:
                    return "PrisonerPanelRethemed.SurgeryApplyMode.PartialUpdate.Tip".Translate();
                default:
                    return string.Empty;
            }
        }
    }
}
