using System.Collections.Generic;
using Verse;

namespace PrisonerPanelRethemed
{
    /// <summary>本模组的存档设置（玩家偏好，存放在 ModSettings 里）。</summary>
    public class PrisonerPanelRethemedSettings : ModSettings
    {
        /// <summary>模组 packageId，同时是 UI Rethemed - Core 里 ModThemeDef 的 mod 键。</summary>
        public const string PackageId = "loss.prisonerpanelrethemed";

        /// <summary>ModThemeDef 里囚犯强调色的键。</summary>
        public const string ColorPrisoner = "prisoner";

        /// <summary>ModThemeDef 里窗口纹样的键。</summary>
        public const string WindowPatternKey = "window";

        public bool defaultBloodfeed = false;
        public bool defaultHemogenFarm = false;
        public string templateFilePath = string.Empty;

        /// <summary>设置页里哪几张卡是展开的（Core 的 SettingsCards 要这个）。</summary>
        public List<string> openSettings = new List<string>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref defaultBloodfeed, "defaultBloodfeed", defaultValue: false);
            Scribe_Values.Look(ref defaultHemogenFarm, "defaultHemogenFarm", defaultValue: false);
            Scribe_Values.Look(ref templateFilePath, "templateFilePath", string.Empty);
            Scribe_Collections.Look(ref openSettings, "openSettings", LookMode.Value);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (openSettings == null)
                {
                    openSettings = new List<string>();
                }
                if (templateFilePath == null)
                {
                    templateFilePath = string.Empty;
                }
            }
        }
    }
}
