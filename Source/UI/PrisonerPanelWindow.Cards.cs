using System;
using PrisonerPanelRethemed.Interaction;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed.UI
{
    public partial class PrisonerPanelWindow
    {
        private const float MinCardWidth = 280f;
        private const float CardGap = 6f;
        private const float CardHeight = 128f;
        private const float CardInfoHeight = 15f;

        private void DrawCardsPart()
        {
            DrawCards(cardsRect);
        }

        private void DrawCards(Rect rect)
        {
            Rect titleBar;
            Rect inner = CoreWidgets.Panel(rect,
                "PrisonerPanelRethemed.Panel.CardsTitle".Translate(shown.Count, prisoners.Count),
                CoreWidgets.Icon("users"), out titleBar);
            if (inner.width <= 4f || inner.height <= 4f)
            {
                return;
            }
            if (prisoners.Count == 0)
            {
                CoreWidgets.Empty(inner, "PrisonerPanelRethemed.Panel.NoPrisoners".Translate());
                return;
            }
            if (shown.Count == 0)
            {
                CoreWidgets.Empty(inner, "PrisonerPanelRethemed.Panel.NoMatches".Translate());
                return;
            }
            DrawCardGrid(inner);
        }

        private static int ColumnsFor(float width)
        {
            return Mathf.Max(1, Mathf.FloorToInt((width + CardGap) / (MinCardWidth + CardGap)));
        }

        private static float ContentHeightFor(int count, int columns)
        {
            if (count <= 0)
            {
                return 0f;
            }
            int rows = Mathf.CeilToInt(count / (float)columns);
            return rows * CardHeight + Mathf.Max(0, rows - 1) * CardGap;
        }

        private void DrawCardGrid(Rect listRect)
        {
            if (listRect.width <= 1f || listRect.height <= 1f)
            {
                return;
            }

            // 与 GeneExtractionWindow 相同的两趟算法：先按无滚动条宽度算内容高度，
            // 放不下时滚动条出现，再按窄 22px 的宽度重算列数，保证滚动条出现/消失不跳。
            float fullWidth = listRect.width;
            int columnsNoBar = ColumnsFor(fullWidth);
            float heightNoBar = ContentHeightFor(shown.Count, columnsNoBar);
            float contentHeight;
            if (heightNoBar <= listRect.height)
            {
                contentHeight = heightNoBar;
            }
            else
            {
                int columnsWithBar = ColumnsFor(Mathf.Max(0f, fullWidth - Theme.ScrollBarRoom));
                contentHeight = ContentHeightFor(shown.Count, columnsWithBar);
            }

            Rect view = Theme.BeginScroll(listRect, ref cardsScroll, contentHeight);
            try
            {
                int columns = ColumnsFor(view.width);
                float cardWidth = (view.width - CardGap * (columns - 1)) / columns;
                if (cardWidth <= 1f)
                {
                    return;
                }
                int rowCount = Mathf.CeilToInt(shown.Count / (float)columns);
                float rowStride = CardHeight + CardGap;

                int firstRow = Mathf.Max(0, Mathf.FloorToInt(cardsScroll.y / rowStride) - 1);
                int lastRow = Mathf.Min(rowCount - 1,
                    Mathf.CeilToInt((cardsScroll.y + listRect.height) / rowStride));
                for (int row = firstRow; row <= lastRow; row++)
                {
                    for (int column = 0; column < columns; column++)
                    {
                        int index = row * columns + column;
                        if (index >= shown.Count)
                        {
                            break;
                        }
                        Rect cardRect = new Rect(view.x + column * (cardWidth + CardGap),
                            row * rowStride, cardWidth, CardHeight);
                        DrawCard(cardRect, shown[index]);
                    }
                }
            }
            finally
            {
                Theme.EndScroll();
            }
        }

        private void DrawCard(Rect rect, Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            bool on = selectedPawn == pawn;
            Color accent = ThemeColors.PrisonerAccent();
            CoreWidgets.Card(rect, on: on, accent: accent, hoverable: true);

            Rect portrait = new Rect(rect.x + 8f, rect.y + 8f, 52f, 52f);
            CoreWidgets.Portrait(portrait, pawn, accent);

            float contentX = portrait.xMax + 8f;
            float tagsRight = rect.xMax - 8f;
            float tagY = rect.y + 8f;
            float tagHeight = 20f;
            float minTagLeft = contentX + 64f;

            PrisonBreakInfo breakInfo = PrisonerQueries.GetPrisonBreak(pawn);
            if (breakInfo.Breaking)
            {
                tagsRight = DrawCardTag(tagsRight, tagY, tagHeight, minTagLeft,
                    "PrisonerPanelRethemed.Panel.Breaking".Translate(),
                    CoreWidgets.Icon("warning"), Theme.TextRed);
            }
            if (pawn.guest != null && pawn.guest.Recruitable && pawn.guest.Resistance <= 0f && !pawn.IsWildMan())
            {
                tagsRight = DrawCardTag(tagsRight, tagY, tagHeight, minTagLeft,
                    "PrisonerPanelRethemed.Panel.ReadyToRecruit".Translate(),
                    null, Theme.TextGreen);
            }
            if (pawn.guilt != null && pawn.guilt.IsGuilty)
            {
                tagsRight = DrawCardTag(tagsRight, tagY, tagHeight, minTagLeft,
                    "PrisonerPanelRethemed.Panel.Guilty".Translate(),
                    null, Theme.TextYellow);
            }

            float nameWidth = Mathf.Max(0f, tagsRight - 4f - contentX);
            if (nameWidth > 4f)
            {
                CoreWidgets.Line(new Rect(contentX, rect.y + 8f, nameWidth, 20f),
                    pawn.LabelShortCap ?? string.Empty,
                    on ? CoreWidgets.TextOf(accent) : Theme.TextBright);
            }
            float subWidth = Mathf.Max(0f, rect.xMax - 8f - contentX);
            if (subWidth > 4f)
            {
                CoreWidgets.Line(new Rect(contentX, rect.y + 28f, subWidth, 15f),
                    BuildKindLine(pawn), Theme.TextDim, GameFont.Tiny);
            }

            // 信息行：从 y+66 起共 4 行、行高 15（卡片高 128）。
            Rect row1 = new Rect(rect.x + 8f, rect.y + 66f, rect.width - 16f, CardInfoHeight);
            DrawResistanceAndPrice(row1, pawn);
            Rect row2 = new Rect(rect.x + 8f, rect.y + 81f, rect.width - 16f, CardInfoHeight);
            DrawPrisonBreakRow(row2, breakInfo);
            Rect row3 = new Rect(rect.x + 8f, rect.y + 96f, rect.width - 16f, CardInfoHeight);
            if (ModsConfig.BiotechActive)
            {
                DrawGeneMatchRow(row3, pawn);
            }
            else
            {
                DrawInteractionRow(row3, pawn);
            }
            Rect row4 = new Rect(rect.x + 8f, rect.y + 111f, rect.width - 16f, CardInfoHeight);
            DrawSurgeryRow(row4, pawn);

            CoreWidgets.LazyTip(rect, () => pawn.LabelShortCap ?? string.Empty, () => BuildPawnTip(pawn));

            if (Widgets.ButtonInvisible(rect))
            {
                float now = Time.realtimeSinceStartup;
                bool doubleClick = pawn == lastClickPawn && now - lastClickTime < 0.4f;
                lastClickPawn = pawn;
                lastClickTime = now;
                SelectPawn(pawn);
                if (doubleClick)
                {
                    lastClickPawn = null;
                    Find.Selector.Select(pawn, true, false);
                    CameraJumper.TryJump(pawn);
                }
            }
        }

        private static float DrawCardTag(float right, float y, float height, float minLeft,
            string label, Texture icon, Color color)
        {
            float width = CoreWidgets.TagWidth(label, icon != null);
            if (right - width < minLeft)
            {
                float available = right - minLeft;
                if (available < 36f)
                {
                    return right;
                }
                width = available;
            }
            Rect tagRect = new Rect(right - width, y, width, height);
            CoreWidgets.Tag(tagRect, label, color, icon, color, color, null, null);
            return tagRect.x - 4f;
        }

        private static void DrawCardIcon(Rect row, Texture icon, Color color)
        {
            if (icon == null)
            {
                return;
            }
            CoreWidgets.DrawIcon(new Rect(row.x, Mathf.Round(row.center.y - 6f), 12f, 12f), icon, color);
        }

        private static void DrawCardText(Rect row, float x, float rightPadding, string text, Color color)
        {
            float width = Mathf.Max(0f, row.xMax - rightPadding - x);
            if (width > 2f)
            {
                CoreWidgets.Line(new Rect(x, row.y, width, row.height), text, color, GameFont.Tiny);
            }
        }

        private static void DrawResistanceAndPrice(Rect row, Pawn pawn)
        {
            bool recruitable = pawn.guest != null && pawn.guest.Recruitable;
            float resistance = pawn.guest != null ? pawn.guest.Resistance : 0f;
            Color resText = !recruitable ? Theme.TextDim : (resistance > 0f ? Theme.TextRed : Theme.TextGreen);
            Color resIcon = !recruitable ? Theme.HighlightGray : (resistance > 0f ? Theme.HighlightRed : Theme.HighlightGreen);

            string priceText = PrisonerQueries.MarketValueText(pawn);
            float priceWidth = 12f + 3f + Mathf.Ceil(CoreWidgets.Width(priceText, GameFont.Tiny));
            float priceLeft = row.xMax - priceWidth;

            DrawCardIcon(row, CoreWidgets.Icon("shield"), resIcon);
            float resX = row.x + 16f;
            float resWidth = Mathf.Max(0f, priceLeft - 6f - resX);
            if (resWidth > 4f)
            {
                CoreWidgets.Line(new Rect(resX, row.y, resWidth, row.height),
                    PrisonerQueries.ResistanceText(pawn), resText, GameFont.Tiny);
            }

            float silverX = Mathf.Max(row.x, priceLeft);
            Rect silverRect = new Rect(silverX, Mathf.Round(row.center.y - 6f), 12f, 12f);
            CoreWidgets.SilverIcon(silverRect, 1f);
            DrawCardText(row, silverRect.xMax + 2f, 0f, priceText, Theme.TextSilver);
        }

        private static void DrawPrisonBreakRow(Rect row, PrisonBreakInfo info)
        {
            string text;
            Color textColor;
            Color iconColor;
            if (info.Breaking)
            {
                text = "CurrentlyPrisonBreaking".Translate();
                textColor = Theme.TextRed;
                iconColor = Theme.HighlightRed;
            }
            else if (info.Never)
            {
                text = "Never".Translate();
                textColor = Theme.TextGreen;
                iconColor = Theme.HighlightGreen;
            }
            else
            {
                text = "PeriodDays".Translate((int)info.Days);
                textColor = Theme.TextBlue;
                iconColor = Theme.HighlightBlue;
            }
            DrawCardIcon(row, CoreWidgets.Icon("door"), iconColor);
            DrawCardText(row, row.x + 16f, 0f, text, textColor);
        }

        private static void DrawGeneMatchRow(Rect row, Pawn pawn)
        {
            int count = PrisonerQueries.MatchedGeneCount(pawn);
            string text = "PrisonerPanelRethemed.Panel.GeneMatchCount".Translate(count);
            Color textColor = count > 0 ? Theme.TextGreen : Theme.TextDim;
            Color iconColor = count > 0 ? Theme.HighlightGreen : Theme.HighlightGray;
            DrawCardIcon(row, CoreWidgets.Icon("dna"), iconColor);
            DrawCardText(row, row.x + 16f, 0f, text, textColor);
        }

        private static void DrawInteractionRow(Rect row, Pawn pawn)
        {
            PrisonerInteractionModeDef exclusive = pawn.guest != null ? pawn.guest.ExclusiveInteractionMode : null;
            string text = exclusive != null ? exclusive.LabelCap.ToString() : "None".Translate().ToString();
            DrawCardIcon(row, CoreWidgets.Icon("chats"), Theme.HighlightBlue);
            DrawCardText(row, row.x + 16f, 0f, text, Theme.TextDim);
        }

        private static void DrawSurgeryRow(Rect row, Pawn pawn)
        {
            bool hasPolicy = HasSurgeryPolicy(pawn);
            string text = PrisonerQueries.SurgeryPolicyLabel(pawn);
            DrawCardIcon(row, CoreWidgets.Icon("syringe"),
                hasPolicy ? Theme.HighlightBlue : Theme.HighlightGray);
            DrawCardText(row, row.x + 16f, 0f, text,
                hasPolicy ? Theme.TextBright : Theme.TextDim);
        }

        private static string BuildKindLine(Pawn pawn)
        {
            string kind = pawn.KindLabel != null ? pawn.KindLabel.CapitalizeFirst() : string.Empty;
            string race = pawn.def != null ? pawn.def.LabelCap.ToString() : string.Empty;
            if (kind.NullOrEmpty())
            {
                return race;
            }
            if (race.NullOrEmpty() || string.Equals(race, kind, StringComparison.OrdinalIgnoreCase))
            {
                return kind;
            }
            return kind + " · " + race;
        }
    }
}
