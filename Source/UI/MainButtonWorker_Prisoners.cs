using RimWorld;
using Verse;

namespace PrisonerPanelRethemed.UI
{
    /// <summary>
    /// MainButtonDef 的 worker。不依赖 Harmony：点主按钮就是开关本模组的囚犯面板窗口。
    /// </summary>
    public class MainButtonWorker_Prisoners : MainButtonWorker
    {
        public override void Activate()
        {
            PrisonerPanelWindow open = Find.WindowStack.WindowOfType<PrisonerPanelWindow>();
            if (open != null)
            {
                open.Close();
                return;
            }
            if (Find.CurrentMap == null)
            {
                return;
            }
            Find.WindowStack.Add(new PrisonerPanelWindow());
        }
    }
}
