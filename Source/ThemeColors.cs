using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed
{
    /// <summary>
    /// 本模组在 Core 里的颜色与纹样。每次绘制时读取，不缓存 Color / PatternDef，
    /// 这样玩家改配色或 Era Looks 切换时代后立即生效。
    /// </summary>
    public static class ThemeColors
    {
        public static Color PrisonerAccent()
        {
            return ModThemeDef.For(PrisonerPanelRethemedSettings.PackageId) != null
                ? Theme.ModColor(PrisonerPanelRethemedSettings.PackageId, PrisonerPanelRethemedSettings.ColorPrisoner)
                : Theme.HighlightYellow;
        }

        public static PatternDef OwnWindowPattern()
        {
            if (ModThemeDef.For(PrisonerPanelRethemedSettings.PackageId) == null)
            {
                return null;
            }
            return Theme.ModPattern(PrisonerPanelRethemedSettings.PackageId, PrisonerPanelRethemedSettings.WindowPatternKey);
        }
    }
}
