using System.Collections.Generic;
using Verse;

namespace PrisonerPanelRethemed.Compat
{
    /// <summary>
    /// 一个远程（其他 Mod 的）控件要填的字段：要么是内置的几种值（Rect / Pawn / Thing），
    /// 要么调用一个不带参数以外的简单方法算出值（如 RimWorld.HealthCardUtility.ShowBloodLoss）。
    /// </summary>
    public class RemoteWidgetField
    {
        public string field;
        public string value;
        public string method;
    }

    /// <summary>
    /// 条件加载的兼容 Def：声明一个别的 Mod 的控件类、要填的字段和绘制方法。
    /// 只有声明里 &lt;mod&gt; 的 Mod 处于激活状态时才会被反射绑定并使用（见 NiceHealthTabCompat）。
    /// </summary>
    public class RemoteWidgetDef : Def
    {
        public string mod;
        public string view;
        public string draw;
        public string tips;
        public List<RemoteWidgetField> fields = new List<RemoteWidgetField>();

        // 可选的手术预览绑定：要填的控件字段（如 DollWidget.Operations）、
        // 手术列表控件类（提供 Pawn / ThingForMedBills / Selected）和手术选项类
        // （提供 Recipe / Part）。缺任一项就跳过预览绑定，不影响基础纸娃娃。
        public string operationsField;
        public string operationsWidget;
        public string surgeryOption;
    }
}
