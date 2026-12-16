using PrisonerPanelRethemed.Compat;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed.UI
{
    public partial class PrisonerPanelWindow
    {
        /// <summary>
        /// 囚犯详情里的「身体」卡片：复用 Nice Health Tab 的 DollWidget。
        /// 没装 NHT（或绑定失败）时什么都不画、不占高度，布局与原来完全一致。
        /// </summary>
        private float DrawBodySection(float x, float y, float width, Pawn pawn)
        {
            if (!NiceHealthTabCompat.ShouldShowFor(pawn))
            {
                return y;
            }
            float bodyHeight = Mathf.Clamp(width * 1.35f, 360f, 480f);
            Rect rect = new Rect(x, y, width, Theme.GroupHeight(bodyHeight));
            Rect inner = Theme.GroupCard(rect, "PrisonerPanelRethemed.Panel.Body".Translate(),
                null, null, null);
            Rect dollRect = new Rect(inner.x, inner.y, inner.width, bodyHeight);
            NiceHealthTabCompat.Draw(dollRect, pawn, pawn);
            return rect.yMax;
        }
    }
}
