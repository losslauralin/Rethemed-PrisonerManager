using RimWorld;
using Verse;

namespace PrisonerPanelRethemed.Surgery
{
    /// <summary>一个可命名、可复用的囚犯手术方案。</summary>
    public class SurgeryPolicy : Policy
    {
        public RecipeFilter RecipeFilter = new RecipeFilter();
        public bool IsDirty = false;

        protected override string LoadKey => "SurgeryPolicy";

        public SurgeryPolicy()
        {
            RecipeFilter = new RecipeFilter();
        }

        public SurgeryPolicy(int id, string label) : base(id, label)
        {
            RecipeFilter = new RecipeFilter();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref RecipeFilter, "recipeFilter");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && RecipeFilter == null)
            {
                RecipeFilter = new RecipeFilter();
            }
        }

        public override void CopyFrom(Policy other)
        {
            if (other is SurgeryPolicy surgeryPolicy)
            {
                RecipeFilter = surgeryPolicy.RecipeFilter != null
                    ? surgeryPolicy.RecipeFilter.Clone()
                    : new RecipeFilter();
                IsDirty = surgeryPolicy.IsDirty;
            }
        }

        public override bool Equals(object obj)
        {
            return obj is SurgeryPolicy surgeryPolicy && id == surgeryPolicy.id;
        }

        public override int GetHashCode()
        {
            return id.GetHashCode();
        }

        public void MarkDirty()
        {
            IsDirty = true;
        }

        public void ClearDirty()
        {
            IsDirty = false;
        }

        public SurgeryPolicy Clone()
        {
            return new SurgeryPolicy(id, label)
            {
                RecipeFilter = RecipeFilter != null ? RecipeFilter.Clone() : new RecipeFilter(),
                IsDirty = false
            };
        }
    }
}
