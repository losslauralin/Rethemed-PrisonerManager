using Verse;

namespace PrisonerPanelRethemed
{
    /// <summary>
    /// 模组入口。需要设置页时重写 SettingsCategory() 和
    /// DoSettingsWindowContents(Rect inRect)，设置对象用 GetSettings&lt;T&gt;()。
    /// </summary>
    public class PrisonerPanelRethemedMod : Mod
    {
        public const string LogTag = "[PrisonerPanelRethemed]";

        public PrisonerPanelRethemedMod(ModContentPack content) : base(content)
        {
            Log.Message(LogTag + " loaded.");
        }
    }
}
