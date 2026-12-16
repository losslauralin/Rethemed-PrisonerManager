using System;
using System.Collections.Generic;
using System.Text;
using PrisonerPanelRethemed.Genes;
using PrisonerPanelRethemed.Interaction;
using PrisonerPanelRethemed.Surgery;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace PrisonerPanelRethemed.UI
{
    public partial class PrisonerPanelWindow
    {
        private const float DetailHeaderHeight = 70f;
        private const float InteractionRowHeight = 30f;

        private void DrawDetailPart()
        {
            DrawDetail(detailInnerRect);
        }

        private void DrawDetail(Rect inner)
        {
            if (selectedPawn == null || !prisoners.Contains(selectedPawn))
            {
                detailPawn = null;
                detailContentHeight = 0f;
                CoreWidgets.Empty(inner, "PrisonerPanelRethemed.Panel.SelectPrompt".Translate());
                return;
            }
            if (inner.width <= 4f || inner.height <= 4f)
            {
                return;
            }
            Pawn pawn = selectedPawn;
            if (detailPawn != pawn)
            {
                detailPawn = pawn;
                detailScroll = Vector2.zero;
                detailContentHeight = 0f;
            }

            Rect view = Theme.BeginScroll(inner, ref detailScroll, detailContentHeight);
            float endY;
            try
            {
                endY = DrawDetailContent(view, pawn);
            }
            finally
            {
                Theme.EndScroll();
            }
            detailContentHeight = Mathf.Max(0f, endY - view.y);
        }

        private float DrawDetailContent(Rect view, Pawn pawn)
        {
            float x = view.x;
            float width = view.width;
            float y = view.y;

            y = DrawDetailHeader(x, y, width, pawn);
            float bodyEnd = DrawBodySection(x, y + SectionGap, width, pawn);
            if (bodyEnd > y + SectionGap) { y = bodyEnd; }
            y += SectionGap;
            y = DrawStatusSection(x, y, width, pawn);
            y += SectionGap;
            y = DrawInteractionSection(x, y, width, pawn);
            y += SectionGap;
            if (ModsConfig.BiotechActive)
            {
                y = DrawGeneSection(x, y, width, pawn);
                y += SectionGap;
            }
            y = DrawSurgerySection(x, y, width, pawn);
            return y + 2f;
        }

        // ---------------------------------------------------------------- header

        private float DrawDetailHeader(float x, float y, float width, Pawn pawn)
        {
            Rect header = new Rect(x, y, width, DetailHeaderHeight);
            Rect portrait = new Rect(header.x, header.y, 64f, 64f);
            CoreWidgets.Portrait(portrait, pawn, ThemeColors.PrisonerAccent());

            Rect infoRect = new Rect(header.xMax - 26f, header.y + 2f, 24f, 24f);
            Rect jumpRect = new Rect(infoRect.x - 26f, header.y + 2f, 24f, 24f);
            if (CoreWidgets.IconButton(infoRect, CoreWidgets.InfoTex,
                    "PrisonerPanelRethemed.Panel.Info".Translate()))
            {
                Find.WindowStack.Add(new Dialog_InfoCard(pawn));
            }
            if (CoreWidgets.IconButton(jumpRect, CoreWidgets.Icon("crosshair-simple"),
                    "PrisonerPanelRethemed.Panel.Jump".Translate(), null, false, Theme.HighlightBlue,
                    pawn.Spawned && pawn.MapHeld != null, 16f))
            {
                if (pawn.Spawned && pawn.MapHeld != null)
                {
                    Find.Selector.Select(pawn, true, false);
                    CameraJumper.TryJump(pawn);
                }
            }

            float textX = portrait.xMax + 10f;
            float textWidth = Mathf.Max(0f, jumpRect.x - 6f - textX);
            if (textWidth > 4f)
            {
                string name = pawn.LabelShortCap ?? pawn.LabelShort ?? string.Empty;
                CoreWidgets.Line(new Rect(textX, header.y + 2f, textWidth, 24f), name, Theme.TextBright);
                CoreWidgets.Line(new Rect(textX, header.y + 25f, textWidth, 16f),
                    BuildIdentityLine(pawn), Theme.TextDim, GameFont.Tiny);
                if (pawn == Find.Selector.SingleSelectedThing)
                {
                    string label = "PrisonerPanelRethemed.Panel.InGameSelected".Translate();
                    float tagWidth = Mathf.Min(CoreWidgets.TagWidth(label, false), textWidth);
                    if (tagWidth > 12f)
                    {
                        CoreWidgets.Tag(new Rect(textX, header.y + 43f, tagWidth, 20f), label,
                            Theme.TextGreen, null, null, Theme.HighlightGreen, null, null);
                    }
                }
            }
            return header.yMax;
        }

        private static string BuildIdentityLine(Pawn pawn)
        {
            StringBuilder sb = new StringBuilder();
            AppendIdentityPart(sb, pawn.KindLabel != null ? pawn.KindLabel.CapitalizeFirst() : null);
            AppendIdentityPart(sb, pawn.def != null ? pawn.def.LabelCap.ToString() : null);
            AppendIdentityPart(sb, pawn.gender.GetLabel().CapitalizeFirst());
            AppendIdentityPart(sb, pawn.ageTracker != null ? pawn.ageTracker.AgeBiologicalYears.ToString() : null);
            return sb.ToString();
        }

        private static void AppendIdentityPart(StringBuilder sb, string part)
        {
            if (part.NullOrEmpty())
            {
                return;
            }
            if (sb.Length > 0)
            {
                sb.Append(" · ");
            }
            sb.Append(part);
        }

        // ---------------------------------------------------------------- status

        private static float StatusContentHeight(Pawn pawn)
        {
            float height = 0f;
            bool recruitable = pawn.guest != null && pawn.guest.Recruitable;
            height += Theme.StatLineSpan(recruitable);
            if (ModsConfig.IdeologyActive)
            {
                height += Theme.StatLineSpan(true);
            }
            height += Theme.StatLineSpan(false);
            height += Theme.StatLineSpan(false);
            if (pawn.needs != null && pawn.needs.mood != null)
            {
                height += 30f;
            }
            height += Theme.StatLineSpan(false);
            if (pawn.playerSettings != null)
            {
                height += 28f;
            }
            height += 28f;
            return height;
        }

        private float DrawStatusSection(float x, float y, float width, Pawn pawn)
        {
            Rect rect = new Rect(x, y, width, Theme.GroupHeight(StatusContentHeight(pawn)));
            Rect inner = Theme.GroupCard(rect, "PrisonerPanelRethemed.Panel.Status".Translate(), null, null, null);
            float rowX = inner.x;
            float rowW = inner.width;
            float rowY = inner.y;

            bool recruitable = pawn.guest != null && pawn.guest.Recruitable;
            float resistance = pawn.guest != null ? pawn.guest.Resistance : 0f;
            if (recruitable)
            {
                FloatRange? range = pawn.kindDef != null ? pawn.kindDef.initialResistanceRange : null;
                float max = Mathf.Max(10f, Mathf.Max(range.HasValue ? range.Value.max : 0f, resistance));
                float bar = max > 0f ? Mathf.Clamp01(resistance / max) : 0f;
                Color valueColor = resistance > 0f ? Theme.TextRed : Theme.TextGreen;
                Color accent = resistance > 0f ? Theme.HighlightRed : Theme.HighlightGreen;
                Theme.StatLine(ref rowY, rowX, rowW, CoreWidgets.Icon("shield"),
                    "RecruitmentResistance".Translate(), PrisonerQueries.ResistanceText(pawn),
                    valueColor, bar, accent, () => "RecruitmentResistanceDesc".Translate(), accent);
            }
            else
            {
                Theme.StatLine(ref rowY, rowX, rowW, CoreWidgets.Icon("shield"),
                    "RecruitmentResistance".Translate(), "NonRecruitable".Translate(),
                    Theme.TextDim, null, null, () => "RecruitmentResistanceDesc".Translate(),
                    Theme.HighlightGray);
            }

            if (ModsConfig.IdeologyActive)
            {
                float will = pawn.guest != null ? pawn.guest.will : 0f;
                FloatRange? range = pawn.kindDef != null ? pawn.kindDef.initialWillRange : null;
                float max = Mathf.Max(Mathf.Max(range.HasValue ? range.Value.max : 0f, will), 0.1f);
                float bar = Mathf.Clamp01(will / max);
                Theme.StatLine(ref rowY, rowX, rowW, CoreWidgets.Icon("brain"),
                    "WillLevel".Translate(), will.ToString("F1"),
                    will > 0f ? Theme.TextYellow : Theme.TextGreen, bar, Theme.HighlightYellow,
                    () => "WillLevelDesc".Translate(2.5f), Theme.HighlightYellow);
            }

            PrisonBreakInfo breakInfo = PrisonerQueries.GetPrisonBreak(pawn);
            string breakValue = breakInfo.Breaking
                ? "CurrentlyPrisonBreaking".Translate()
                : (breakInfo.Never ? "Never".Translate() : "PeriodDays".Translate((int)breakInfo.Days));
            Color breakColor = breakInfo.Breaking
                ? Theme.TextRed
                : (breakInfo.Never ? Theme.TextGreen : Theme.TextBlue);
            Color breakIcon = breakInfo.Breaking
                ? Theme.HighlightRed
                : (breakInfo.Never ? Theme.HighlightGreen : Theme.HighlightBlue);
            Theme.StatLine(ref rowY, rowX, rowW, CoreWidgets.Icon("door"),
                "PrisonBreakMTBDays".Translate(), breakValue, breakColor, null, null,
                () => BuildPrisonBreakTip(pawn), breakIcon);

            Theme.StatLine(ref rowY, rowX, rowW, ThingDefOf.Silver.uiIcon,
                "SlavePrice".Translate(), PrisonerQueries.MarketValueText(pawn),
                Theme.TextSilver, null, null, () => "SlavePriceDescription".Translate(),
                Theme.HighlightGray);

            if (pawn.needs != null && pawn.needs.mood != null)
            {
                rowY = DrawMoodRow(rowX, rowY, rowW, pawn);
            }

            float bleed = pawn.health != null && pawn.health.hediffSet != null
                ? pawn.health.hediffSet.BleedRateTotal
                : 0f;
            bool bleeding = bleed > 0.01f;
            bool downed = pawn.Downed;
            string healthValue = bleeding
                ? "PrisonerPanelRethemed.Panel.Bleeding".Translate()
                : (downed ? "PrisonerPanelRethemed.Panel.Downed".Translate()
                    : "PrisonerPanelRethemed.Panel.Healthy".Translate());
            Color healthColor = bleeding || downed ? Theme.TextRed : Theme.TextGreen;
            Color healthIcon = bleeding || downed ? Theme.HighlightRed : Theme.HighlightGreen;
            Theme.StatLine(ref rowY, rowX, rowW, CoreWidgets.Icon("first-aid-kit"),
                "PrisonerPanelRethemed.Panel.Health".Translate(), healthValue, healthColor, null, null,
                () => "PrisonerPanelRethemed.Panel.HealthTip".Translate(bleed.ToString("F2")), healthIcon);

            if (pawn.playerSettings != null)
            {
                rowY = DrawMedicalCareRow(rowX, rowY, rowW, pawn);
            }
            rowY = DrawStripRow(rowX, rowY, rowW, pawn);

            return rect.yMax;
        }

        private float DrawMoodRow(float x, float y, float width, Pawn pawn)
        {
            Rect row = new Rect(x, y, width, 30f);
            Need_Mood mood = pawn.needs.mood;
            float level = Mathf.Clamp01(mood.CurLevelPercentage);
            float instant = Mathf.Clamp01(mood.CurInstantLevelPercentage);
            float labelX = row.x + 26f;

            CoreWidgets.DrawIcon(new Rect(row.x, Mathf.Round(row.y + 2f), 18f, 18f),
                CoreWidgets.Icon("smiley"), Theme.HighlightYellow);
            string percent = level.ToStringPercent();
            float valueWidth = Mathf.Ceil(CoreWidgets.Width(percent, GameFont.Small)) + 2f;
            float labelWidth = Mathf.Max(0f, row.width - 26f - valueWidth - 6f);
            CoreWidgets.Line(new Rect(labelX, row.y, labelWidth, 22f), "Mood".Translate(), Theme.TextBright);
            CoreWidgets.Line(new Rect(row.xMax - valueWidth, row.y, valueWidth, 22f), percent,
                Theme.TextBright, GameFont.Small, TextAnchor.MiddleRight);
            CoreWidgets.MoodBar(new Rect(labelX, row.y + 23f, Mathf.Max(0f, row.width - 26f), 6f),
                pawn, level, instant);
            CoreWidgets.LazyTip(row, () => "Mood".Translate(), () => mood.GetTipString());
            return row.yMax;
        }

        private float DrawMedicalCareRow(float x, float y, float width, Pawn pawn)
        {
            Rect row = new Rect(x, y, width, 28f);
            MedicalCareCategory care = pawn.playerSettings.medCare;
            CoreWidgets.DrawIcon(new Rect(row.x, Mathf.Round(row.center.y - 9f), 18f, 18f),
                CoreWidgets.Icon("first-aid-kit"), Theme.HighlightBlue);

            float labelX = row.x + 26f;
            float buttonsWidth = CareLooks.ButtonsWidth(CareLooks.Levels().Count, 24f);
            float buttonsX = Mathf.Max(labelX, row.xMax - buttonsWidth);
            string careLabel = CareLooks.Label(care);
            float valueWidth = Mathf.Min(Mathf.Ceil(CoreWidgets.Width(careLabel, GameFont.Tiny)) + 2f,
                Mathf.Max(0f, buttonsX - 8f - labelX));
            float labelWidth = Mathf.Max(0f,
                buttonsX - 8f - labelX - (valueWidth > 12f ? valueWidth + 6f : 0f));
            if (labelWidth > 4f)
            {
                CoreWidgets.Line(new Rect(labelX, row.y, labelWidth, row.height),
                    "PrisonerPanelRethemed.Panel.MedicalCare".Translate(), Theme.TextBright);
            }
            if (valueWidth > 12f)
            {
                CoreWidgets.Line(new Rect(buttonsX - 8f - valueWidth, row.y, valueWidth, row.height),
                    careLabel, Theme.TextDim, GameFont.Tiny, TextAnchor.MiddleRight);
            }
            if (buttonsX + buttonsWidth <= row.xMax + 0.5f)
            {
                MedicalCareCategory? picked = CareLooks.Buttons(
                    new Vector2(buttonsX, Mathf.Round(row.center.y - 12f)), 24f, care);
                if (picked.HasValue && pawn.playerSettings != null)
                {
                    pawn.playerSettings.medCare = picked.Value;
                }
            }
            return row.yMax;
        }

        private float DrawStripRow(float x, float y, float width, Pawn pawn)
        {
            Rect row = new Rect(x, y, width, 28f);
            bool hasStrip = PrisonerQueries.HasStrip(pawn);
            string label = hasStrip
                ? "DesignatorStrip".Translate().ToString() + " / " + "On".Translate().ToString()
                : "DesignatorStrip".Translate().ToString();
            if (CoreWidgets.Button(row, label, CoreWidgets.Icon("t-shirt"), Theme.HighlightBlue,
                    pawn.Spawned, "PrisonerPanelRethemed.Panel.Stripping".Translate(),
                    GameFont.Small, null, hasStrip))
            {
                PrisonerQueries.SetStrip(pawn, !hasStrip);
            }
            return row.yMax;
        }

        private static string BuildPrisonBreakTip(Pawn pawn)
        {
            string tip = "PrisonBreakMTBDaysDescription".Translate();
            PrisonBreakInfo info = PrisonerQueries.GetPrisonBreak(pawn);
            if (!info.Reasons.NullOrEmpty())
            {
                tip = tip + "\n\n" + info.Reasons.TrimEnd();
            }
            return tip;
        }

        // ----------------------------------------------------------- interaction

        private float DrawInteractionSection(float x, float y, float width, Pawn pawn)
        {
            List<PrisonerInteractionModeDef> exclusive = PrisonerInteractionUtils.ExclusiveModesFor(pawn);
            List<PrisonerInteractionModeDef> ongoing = PrisonerInteractionUtils.OngoingModesFor(pawn);
            int exclusiveCount = exclusive != null ? exclusive.Count : 0;
            int ongoingCount = ongoing != null ? ongoing.Count : 0;
            float contentHeight;
            if (exclusiveCount + ongoingCount == 0)
            {
                contentHeight = 26f;
            }
            else
            {
                contentHeight = exclusiveCount * InteractionRowHeight
                    + ((exclusiveCount > 0 && ongoingCount > 0) ? 4f : 0f)
                    + ongoingCount * InteractionRowHeight;
            }

            Rect rect = new Rect(x, y, width, Theme.GroupHeight(contentHeight));
            Rect inner = Theme.GroupCard(rect, "PrisonerPanelRethemed.Panel.Interaction".Translate(),
                null, null, null);
            if (exclusiveCount + ongoingCount == 0)
            {
                CoreWidgets.Empty(new Rect(inner.x, inner.y, inner.width, 26f),
                    "PrisonerPanelRethemed.Panel.NoInteractions".Translate());
                return rect.yMax;
            }

            float rowY = inner.y;
            PrisonerInteractionModeDef current = PrisonerQueries.ExclusiveMode(pawn);
            for (int i = 0; i < exclusiveCount; i++)
            {
                PrisonerInteractionModeDef mode = exclusive[i];
                if (mode == null)
                {
                    continue;
                }
                Rect row = new Rect(inner.x, rowY, inner.width, InteractionRowHeight);
                bool chosen = mode == current;
                float hover = CoreWidgets.ListRow(row, chosen, i % 2 == 1, Theme.HighlightGreen);
                Rect iconRect = new Rect(row.x + 6f, Mathf.Round(row.center.y - 11f), 22f, 22f);
                CoreWidgets.IconSquare(iconRect, ModeIcon(mode),
                    chosen ? Theme.HighlightGreen : Theme.HighlightGray);
                Rect tickRect = new Rect(row.xMax - 6f - 20f, Mathf.Round(row.center.y - 10f), 20f, 20f);
                float labelX = iconRect.xMax + 8f;
                float labelWidth = Mathf.Max(0f, tickRect.x - 8f - labelX);
                CoreWidgets.Line(new Rect(labelX, row.y, labelWidth, row.height), mode.LabelCap,
                    chosen ? CoreWidgets.TextOf(Theme.HighlightGreen) : Theme.TextBright);
                CoreWidgets.TickFace(tickRect, chosen, Theme.HighlightGreen, hover);
                CoreWidgets.LazyTip(row, () => mode.LabelCap, () => mode.description ?? string.Empty);
                if (Widgets.ButtonInvisible(row) && !chosen && pawn.guest != null)
                {
                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    pawn.guest.SetExclusiveInteraction(mode);
                    PrisonerInteractionUtils.InteractionModeChanged(mode, pawn);
                }
                rowY += InteractionRowHeight;
            }
            if (exclusiveCount > 0 && ongoingCount > 0)
            {
                rowY += 4f;
            }
            for (int i = 0; i < ongoingCount; i++)
            {
                PrisonerInteractionModeDef mode = ongoing[i];
                if (mode == null)
                {
                    continue;
                }
                Rect row = new Rect(inner.x, rowY, inner.width, InteractionRowHeight);
                bool on = PrisonerQueries.IsOngoingMode(pawn, mode);
                CoreWidgets.ListRow(row, false, i % 2 == 1, Theme.HighlightGreen);
                Rect iconRect = new Rect(row.x + 6f, Mathf.Round(row.center.y - 11f), 22f, 22f);
                CoreWidgets.IconSquare(iconRect, ModeIcon(mode),
                    on ? Theme.HighlightGreen : Theme.HighlightGray);
                Rect switchRect = new Rect(row.xMax - 6f - 34f, Mathf.Round(row.center.y - 9f), 34f, 18f);
                float labelX = iconRect.xMax + 8f;
                float labelWidth = Mathf.Max(0f, switchRect.x - 8f - labelX);
                CoreWidgets.Line(new Rect(labelX, row.y, labelWidth, row.height), mode.LabelCap,
                    on ? Theme.TextBright : Theme.TextDim);
                CoreWidgets.Switch(switchRect, on, Theme.HighlightGreen, true);
                CoreWidgets.LazyTip(row, () => mode.LabelCap, () => mode.description ?? string.Empty);
                if (Widgets.ButtonInvisible(row))
                {
                    bool newOn = !on;
                    if (mode == PrisonerInteractionModeDefOf.Bloodfeed)
                    {
                        PrisonerQueries.SetBloodfeed(pawn, newOn);
                    }
                    else if (mode == PrisonerInteractionModeDefOf.HemogenFarm)
                    {
                        PrisonerQueries.SetHemogenFarm(pawn, newOn);
                    }
                    else if (pawn.guest != null)
                    {
                        pawn.guest.ToggleNonExclusiveInteraction(mode, newOn);
                    }
                    (newOn ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
                }
                rowY += InteractionRowHeight;
            }
            return rect.yMax;
        }

        private static Texture ModeIcon(PrisonerInteractionModeDef mode)
        {
            if (mode == null)
            {
                return CoreWidgets.Icon("chats");
            }
            Texture icon = GameIcons.For(mode);
            if (icon != null)
            {
                return icon;
            }
            switch (mode.defName)
            {
                case "MaintainOnly":
                    return CoreWidgets.Icon("lock");
                case "AttemptRecruit":
                    return CoreWidgets.Icon("handshake");
                case "ReduceResistance":
                    return CoreWidgets.Icon("chat-text");
                case "Release":
                    return CoreWidgets.Icon("arrow-square-out");
                case "Execution":
                    return CoreWidgets.Icon("skull");
                case "Enslave":
                    return CoreWidgets.Icon("hand-fist");
                case "ReduceWill":
                    return CoreWidgets.Icon("chat-slash");
                case "Convert":
                    return CoreWidgets.Icon("hands-praying");
                case "Bloodfeed":
                    return CoreWidgets.Icon("heartbeat");
                case "HemogenFarm":
                    return CoreWidgets.Icon("heart");
                case "Study":
                    return CoreWidgets.Icon("book-open");
                case "Interrogate":
                    return CoreWidgets.Icon("chats-circle");
                default:
                    return CoreWidgets.Icon("chats");
            }
        }

        // ------------------------------------------------------------------ gene

        private float DrawGeneSection(float x, float y, float width, Pawn pawn)
        {
            GeneExtractionStorage storage = GeneExtractionStorage.Instance;
            bool running = storage != null && storage.IsOpen();
            List<GeneDef> genes = PrisonerQueries.MatchedGenes(pawn);
            int count = genes != null ? genes.Count : 0;
            string names = count > 0 ? JoinGeneNames(genes) : null;
            bool blocked = pawn.health != null && pawn.health.hediffSet != null
                && (pawn.health.hediffSet.HasHediff(HediffDefOf.XenogermReplicating)
                    || pawn.health.hediffSet.HasHediff(HediffDefOf.XenogermLossShock));

            const float statusHeight = 20f;
            const float countHeight = 18f;
            const float emptyHeight = 18f;
            const float gap = 4f;
            const float buttonHeight = 26f;

            float innerWidth = Mathf.Max(0f, width - 16f);
            float genesHeight = count > 0
                ? Mathf.Max(emptyHeight, WrappedHeight(names, innerWidth, GameFont.Tiny))
                : emptyHeight;
            float contentHeight = statusHeight + gap + countHeight + 2f + genesHeight + gap
                + (blocked ? 18f + gap : 0f) + buttonHeight;

            Rect rect = new Rect(x, y, width, Theme.GroupHeight(contentHeight));
            Rect inner = Theme.GroupCard(rect, "PrisonerPanelRethemed.Panel.Gene".Translate(), null, null, null);
            float rowY = inner.y;

            string statusText = running
                ? "PrisonerPanelRethemed.Panel.GeneRunning".Translate()
                : "PrisonerPanelRethemed.Panel.GeneStopped".Translate();
            CoreWidgets.Line(new Rect(inner.x, rowY, inner.width, statusHeight), statusText,
                running ? Theme.TextGreen : Theme.TextDim);
            rowY += statusHeight + gap;

            CoreWidgets.Line(new Rect(inner.x, rowY, inner.width, countHeight),
                "PrisonerPanelRethemed.Panel.GeneMatchCount".Translate(count),
                count > 0 ? Theme.TextGreen : Theme.TextDim, GameFont.Tiny);
            rowY += countHeight + 2f;

            if (count > 0)
            {
                Text.WordWrap = true;
                CoreWidgets.Wrapped(ref rowY, inner.x, inner.width, names, Theme.TextBright, GameFont.Tiny);
            }
            else
            {
                CoreWidgets.Line(new Rect(inner.x, rowY, inner.width, emptyHeight),
                    "PrisonerPanelRethemed.Panel.NoMatchingGenes".Translate(),
                    Theme.TextDim, GameFont.Tiny);
                rowY += emptyHeight;
            }
            rowY += gap;

            if (blocked)
            {
                CoreWidgets.Line(new Rect(inner.x, rowY, inner.width, 18f),
                    "PrisonerPanelRethemed.Panel.GeneBlocked".Translate(),
                    Theme.TextYellow, GameFont.Tiny);
                rowY += 18f + gap;
            }

            Rect buttonRect = new Rect(inner.x, rowY, inner.width, buttonHeight);
            if (CoreWidgets.Button(buttonRect, "PrisonerPanelRethemed.Panel.GenePolicy".Translate(),
                    CoreWidgets.Icon("dna"),
                    running ? Theme.HighlightGreen : Theme.HighlightBlue, true, null, GameFont.Small, null, running))
            {
                ToggleGenePolicyWindow();
            }
            return rect.yMax;
        }

        private static float WrappedHeight(string text, float width, GameFont font)
        {
            if (text.NullOrEmpty() || width <= 1f)
            {
                return 0f;
            }
            Text.Font = font;
            bool wrap = Text.WordWrap;
            Text.WordWrap = true;
            float height = Text.CalcHeight(text, width);
            Text.WordWrap = wrap;
            Text.Font = GameFont.Small;
            return height;
        }

        private static string JoinGeneNames(List<GeneDef> genes)
        {
            if (genes == null || genes.Count == 0)
            {
                return string.Empty;
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < genes.Count; i++)
            {
                GeneDef gene = genes[i];
                if (gene == null)
                {
                    continue;
                }
                if (sb.Length > 0)
                {
                    sb.Append(" · ");
                }
                sb.Append(gene.LabelCap.ToString());
            }
            return sb.ToString();
        }

        // --------------------------------------------------------------- surgery

        private float DrawSurgerySection(float x, float y, float width, Pawn pawn)
        {
            SurgeryPolicyStorage storage = SurgeryPolicyStorage.Instance;
            if (storage == null)
            {
                Rect noGameRect = new Rect(x, y, width, Theme.GroupHeight(26f));
                Rect noGameInner = Theme.GroupCard(noGameRect,
                    "PrisonerPanelRethemed.Panel.Surgery".Translate(), null, null, null);
                CoreWidgets.Empty(new Rect(noGameInner.x, noGameInner.y, noGameInner.width, 26f),
                    "PrisonerPanelRethemed.Surgery.NoGame".Translate());
                return noGameRect.yMax;
            }

            const float lineHeight = 20f;
            const float gap = 4f;
            const float buttonHeight = 26f;
            float contentHeight = lineHeight + gap + buttonHeight;
            Rect rect = new Rect(x, y, width, Theme.GroupHeight(contentHeight));
            Rect inner = Theme.GroupCard(rect, "PrisonerPanelRethemed.Panel.Surgery".Translate(),
                null, null, null);
            float rowY = inner.y;

            string policyLabel = PrisonerQueries.SurgeryPolicyLabel(pawn);
            int bills = pawn.health != null && pawn.health.surgeryBills != null
                ? pawn.health.surgeryBills.Count
                : 0;
            string billsLabel = "PrisonerPanelRethemed.Panel.BillCount".Translate(bills);
            float billsWidth = Mathf.Min(Mathf.Ceil(CoreWidgets.Width(billsLabel, GameFont.Tiny)) + 2f,
                inner.width * 0.5f);
            float policyWidth = Mathf.Max(0f, inner.width - billsWidth - 8f);
            CoreWidgets.Line(new Rect(inner.x, rowY, policyWidth, lineHeight),
                "PrisonerPanelRethemed.Panel.CurrentSurgery".Translate() + ": " + policyLabel,
                Theme.TextBright, GameFont.Tiny);
            CoreWidgets.Line(new Rect(inner.xMax - billsWidth, rowY, billsWidth, lineHeight),
                billsLabel, Theme.TextDim, GameFont.Tiny, TextAnchor.MiddleRight);
            rowY += lineHeight + gap;

            float half = Mathf.Floor((inner.width - ToolGap) / 2f);
            Rect chooseRect = new Rect(inner.x, rowY, half, buttonHeight);
            Rect manageRect = new Rect(chooseRect.xMax + ToolGap, rowY,
                Mathf.Max(0f, inner.width - half - ToolGap), buttonHeight);

            if (CoreWidgets.Button(chooseRect, "PrisonerPanelRethemed.Panel.ChooseSurgery".Translate(),
                    CoreWidgets.Icon("syringe"), Theme.HighlightBlue))
            {
                OpenSurgeryMenu(storage, pawn);
            }
            if (CoreWidgets.Button(manageRect, "PrisonerPanelRethemed.Panel.ManagePolicies".Translate(),
                    CoreWidgets.Icon("sliders"), Theme.HighlightBlue))
            {
                Find.WindowStack.Add(new SurgeryPolicyWindow());
            }
            return rect.yMax;
        }

        private static void OpenSurgeryMenu(SurgeryPolicyStorage storage, Pawn pawn)
        {
            if (storage == null || pawn == null)
            {
                return;
            }
            List<SurgeryPolicy> policies = storage.GetAllSurgeryPolicy();
            SurgeryPolicy current = storage.GetPawnSurgeryPolicy(pawn);
            List<ThemedMenuOption> options = new List<ThemedMenuOption>();
            if (policies != null)
            {
                for (int i = 0; i < policies.Count; i++)
                {
                    SurgeryPolicy policy = policies[i];
                    if (policy == null)
                    {
                        continue;
                    }
                    SurgeryPolicy local = policy;
                    bool selected = current != null
                        && (ReferenceEquals(current, local) || current.id == local.id);
                    string label = storage.IsNonePolicy(local)
                        ? "None".Translate().ToString()
                        : local.RenamableLabel;
                    options.Add(new ThemedMenuOption
                    {
                        label = label,
                        icon = CoreWidgets.Icon("syringe"),
                        iconColor = Theme.HighlightBlue,
                        selected = selected,
                        action = delegate
                        {
                            storage.SetPawnSurgeryPolicy(pawn, local);
                        }
                    });
                }
            }
            Failsafe.Later(delegate
            {
                Find.WindowStack.Add(ThemedMenu.For(
                    "PrisonerPanelRethemed.Panel.ChooseSurgery".Translate(), options));
            });
        }

        // ------------------------------------------------------------------ tips

        private static string BuildPawnTip(Pawn pawn)
        {
            if (pawn == null)
            {
                return string.Empty;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(BuildIdentityLine(pawn));
            sb.AppendLine();
            sb.AppendLine("RecruitmentResistance".Translate() + ": " + PrisonerQueries.ResistanceText(pawn));
            if (ModsConfig.IdeologyActive)
            {
                float will = pawn.guest != null ? pawn.guest.will : 0f;
                sb.AppendLine("WillLevel".Translate() + ": " + will.ToString("F1"));
            }
            PrisonBreakInfo info = PrisonerQueries.GetPrisonBreak(pawn);
            string breakText = info.Breaking
                ? "CurrentlyPrisonBreaking".Translate()
                : (info.Never ? "Never".Translate() : "PeriodDays".Translate((int)info.Days));
            sb.AppendLine("PrisonBreakMTBDays".Translate() + ": " + breakText);
            if (!info.Reasons.NullOrEmpty())
            {
                sb.AppendLine(info.Reasons.TrimEnd());
            }
            sb.AppendLine("SlavePrice".Translate() + ": " + PrisonerQueries.MarketValueText(pawn));
            PrisonerInteractionModeDef exclusive = pawn.guest != null ? pawn.guest.ExclusiveInteractionMode : null;
            sb.AppendLine("PrisonerPanelRethemed.Panel.Interaction".Translate() + ": "
                + (exclusive != null ? exclusive.LabelCap.ToString() : "None".Translate().ToString()));
            if (ModsConfig.BiotechActive)
            {
                List<GeneDef> genes = PrisonerQueries.MatchedGenes(pawn);
                string names = genes != null && genes.Count > 0
                    ? JoinGeneNames(genes)
                    : "PrisonerPanelRethemed.Panel.NoMatchingGenes".Translate().ToString();
                sb.AppendLine("PrisonerPanelRethemed.Panel.MatchedGenes".Translate() + ": " + names);
            }
            sb.AppendLine("PrisonerPanelRethemed.Panel.Surgery".Translate() + ": "
                + PrisonerQueries.SurgeryPolicyLabel(pawn));
            float bleed = pawn.health != null && pawn.health.hediffSet != null
                ? pawn.health.hediffSet.BleedRateTotal
                : 0f;
            string health = bleed > 0.01f
                ? "PrisonerPanelRethemed.Panel.Bleeding".Translate()
                : (pawn.Downed
                    ? "PrisonerPanelRethemed.Panel.Downed".Translate()
                    : "PrisonerPanelRethemed.Panel.Healthy".Translate());
            sb.AppendLine("PrisonerPanelRethemed.Panel.Health".Translate() + ": " + health);
            if (pawn.guest != null && pawn.guest.Recruitable && pawn.guest.Resistance <= 0f && !pawn.IsWildMan())
            {
                sb.AppendLine("PrisonerPanelRethemed.Panel.ReadyToRecruit".Translate());
            }
            if (pawn.guilt != null && pawn.guilt.IsGuilty)
            {
                sb.AppendLine("PrisonerPanelRethemed.Panel.Guilty".Translate());
            }
            return sb.ToString().TrimEnd();
        }
    }
}
