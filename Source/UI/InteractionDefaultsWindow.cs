using System;
using System.Collections.Generic;
using System.Linq;
using PrisonerPanelRethemed.Interaction;
using PrisonerPanelRethemed.Surgery;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace PrisonerPanelRethemed.UI
{
    /// <summary>
    /// 囚犯互动默认设置窗口：按平等对待 / 种族 / 性别 / 种族加性别配置默认互动模式。
    /// 所有选择即时写入 <see cref="InteractionSettingStorage"/>，没有保存按钮。
    /// 颜色只在绘制时向 Core 的 Theme 读取，不缓存 Color。
    /// </summary>
    public class InteractionDefaultsWindow : ThemedPopup
    {
        private const string ModePart = "PrisonerPanelRethemed.Interaction.Part.Mode";
        private const string ChoicesPart = "PrisonerPanelRethemed.Interaction.Part.Choices";

        private const float ToolbarHeight = 30f;
        private const float FooterGap = 6f;
        private const float PanelGap = 6f;
        private const float HeadingHeight = 24f;
        private const float RowHeight = 36f;
        private const float RaceRowHeight = 30f;
        private const float SectionGap = 8f;
        private const float NotSetHeight = 18f;
        private const float MinPickerListHeight = 168f;
        private const float TwoColumnMinWidth = 460f;

        private readonly PrisonerInteractionSettingMode[] modeOrder =
        {
            PrisonerInteractionSettingMode.EqualTreatment,
            PrisonerInteractionSettingMode.ByRace,
            PrisonerInteractionSettingMode.ByGender,
            PrisonerInteractionSettingMode.ByRaceAndGender
        };

        private readonly string[] modeLabels = new string[4];
        private readonly string[] modeTips = new string[4];

        private readonly Action drawModeAction;
        private readonly Action drawChoicesAction;

        private InteractionSettingStorage storage;
        private Rect modeBarRect;
        private Rect choicesRect;

        private PrisonerInteractionSettingMode currentMode = PrisonerInteractionSettingMode.EqualTreatment;
        private bool initialized;

        private ThingDef selectedRace;
        private List<ThingDef> races;
        private List<PrisonerInteractionModeDef> exclusiveModes;

        private Vector2 contentScroll;
        private Vector2 defaultScroll;
        private Vector2 raceScroll;
        private Vector2 genderScrollMale;
        private Vector2 genderScrollFemale;
        private Vector2 raceGenderScrollMale;
        private Vector2 raceGenderScrollFemale;

        public InteractionDefaultsWindow()
        {
            OpensWith(RevealLook.Rise);
            resizeable = true;
            onlyOneOfTypeAllowed = true;
            closeOnCancel = true;
            closeOnAccept = false;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;

            drawModeAction = DrawModeBar;
            drawChoicesAction = DrawChoicesPanel;

            Failsafe.Label(ModePart, ModePart);
            Failsafe.Label(ChoicesPart, ChoicesPart);
        }

        public override Vector2 InitialSize => new Vector2(920f, 660f);

        protected override void Contents(Rect inRect)
        {
            PatternDef own = ThemeColors.OwnWindowPattern();
            if (own == null)
            {
                DrawContents(inRect);
                return;
            }
            using (Theme.PatternScope(own))
            {
                DrawContents(inRect);
            }
        }

        private void DrawContents(Rect inRect)
        {
            Rect body = TitleBar(inRect, CoreWidgets.Icon("chats"), "PrisonerPanelRethemed.Interaction.WindowTitle".Translate(), null, null);
            if (body.width <= 0f || body.height <= 0f)
            {
                return;
            }

            storage = InteractionSettingStorage.Instance;
            if (storage == null)
            {
                CoreWidgets.Empty(body, "PrisonerPanelRethemed.Interaction.NoGame".Translate());
                return;
            }

            if (!initialized)
            {
                currentMode = storage.GetCurrentMode();
                initialized = true;
            }

            if (!modeOrder.Contains(currentMode))
            {
                currentMode = PrisonerInteractionSettingMode.EqualTreatment;
            }

            float footerHeight = CoreWidgets.FooterHeight;
            Rect footer = new Rect(body.x, Mathf.Max(body.y, body.yMax - footerHeight), body.width, Mathf.Min(footerHeight, body.height));
            modeBarRect = new Rect(body.x, body.y, body.width, Mathf.Min(ToolbarHeight, Mathf.Max(0f, footer.y - body.y)));
            float panelTop = modeBarRect.yMax + PanelGap;
            float panelBottom = footer.y - FooterGap;
            choicesRect = new Rect(body.x, panelTop, body.width, Mathf.Max(0f, panelBottom - panelTop));

            if (modeBarRect.height > 0f)
            {
                DrawGuarded(ModePart, drawModeAction, modeBarRect);
            }
            if (choicesRect.height > 0f && choicesRect.width > 0f)
            {
                DrawGuarded(ChoicesPart, drawChoicesAction, choicesRect);
            }
            DrawFooter(footer);
        }

        /// <summary>
        /// 部件出错只关掉这一块：ThemedPopup 外面已经 Watch 了一圈，所以这里用
        /// Isolated 取异常再交给 Fail 记录，不能让整个窗口连带关闭。
        /// </summary>
        private static void DrawGuarded(string part, Action draw, Rect rect)
        {
            if (Failsafe.Failed(part))
            {
                CoreWidgets.Empty(rect, "PrisonerPanelRethemed.PartFailed".Translate());
                return;
            }
            string problem = Failsafe.Isolated(draw);
            if (problem != null)
            {
                Failsafe.Fail(part, problem);
            }
        }

        // --------------------------------------------------------------- data

        private List<PrisonerInteractionModeDef> GetExclusiveModes()
        {
            if (exclusiveModes == null)
            {
                exclusiveModes = DefDatabase<PrisonerInteractionModeDef>.AllDefsListForReading
                    .Where(d => d != null && !d.isNonExclusiveInteraction)
                    .OrderBy(d => d.listOrder)
                    .ToList();
            }
            return exclusiveModes;
        }

        private List<ThingDef> GetRaces()
        {
            if (races == null)
            {
                races = RaceUtils.GetAllRaces().ToList();
            }
            return races;
        }

        private void EnsureRaceSelection(List<ThingDef> list)
        {
            if (list == null || list.Count == 0)
            {
                selectedRace = null;
                return;
            }
            if (selectedRace == null || !list.Contains(selectedRace))
            {
                selectedRace = list[0];
            }
        }

        private int IndexOfMode(PrisonerInteractionSettingMode mode)
        {
            for (int i = 0; i < modeOrder.Length; i++)
            {
                if (modeOrder[i] == mode)
                {
                    return i;
                }
            }
            return -1;
        }

        private void SwitchMode(int pickedIndex)
        {
            if (pickedIndex < 0 || pickedIndex >= modeOrder.Length)
            {
                return;
            }
            PrisonerInteractionSettingMode newMode = modeOrder[pickedIndex];
            if (newMode == currentMode)
            {
                return;
            }
            currentMode = newMode;
            if (storage != null)
            {
                storage.SetCurrentMode(newMode);
            }
            selectedRace = null;
            ResetScrolls();
        }

        private void ResetScrolls()
        {
            contentScroll = Vector2.zero;
            defaultScroll = Vector2.zero;
            raceScroll = Vector2.zero;
            genderScrollMale = Vector2.zero;
            genderScrollFemale = Vector2.zero;
            raceGenderScrollMale = Vector2.zero;
            raceGenderScrollFemale = Vector2.zero;
        }

        private void ResetRaceScrolls()
        {
            raceScroll = Vector2.zero;
            raceGenderScrollMale = Vector2.zero;
            raceGenderScrollFemale = Vector2.zero;
        }

        // -------------------------------------------------------------- footer

        private void DrawFooter(Rect footer)
        {
            if (footer.width <= 0f || footer.height <= 0f)
            {
                return;
            }
            string doneLabel = "PrisonerPanelRethemed.Interaction.Done".Translate();
            float doneWidth = Mathf.Max(160f, CoreWidgets.ButtonWidth(doneLabel, true));
            doneWidth = Mathf.Min(doneWidth, footer.width);
            Rect doneRect = new Rect(footer.xMax - doneWidth, footer.y, doneWidth, footer.height);

            if (doneWidth < footer.width)
            {
                CoreWidgets.FooterNote(footer, footer.x, doneRect.x - 8f,
                    "PrisonerPanelRethemed.Interaction.ApplyNote".Translate(), false);
            }
            if (CoreWidgets.Button(doneRect, doneLabel, CoreWidgets.CheckTex, Theme.HighlightGreen, raised: true))
            {
                Close();
            }
        }

        // --------------------------------------------------------------- mode bar

        private void DrawModeBar()
        {
            Rect rect = modeBarRect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }
            for (int i = 0; i < modeOrder.Length; i++)
            {
                modeLabels[i] = modeOrder[i].Label();
                modeTips[i] = modeOrder[i].Tip();
            }

            float needed = SegmentsWidth(modeLabels, modeLabels.Length);
            int picked = -1;
            if (needed <= rect.width)
            {
                Rect bar = new Rect(rect.x, rect.y, needed, rect.height);
                picked = CoreWidgets.Segments(bar, modeLabels, IndexOfMode(currentMode), Theme.HighlightBlue,
                    "PrisonerPanelRethemed.Interaction.Mode".Translate(),
                    "PrisonerPanelRethemed.Interaction.Mode.Tip".Translate());
            }
            else
            {
                // 标签放不下时退化为 PageTabs：它按比例压缩宽度并截断标签，不会溢出到窗口外。
                picked = CoreWidgets.PageTabs(rect, modeLabels, null, modeTips, IndexOfMode(currentMode), Theme.HighlightBlue);
            }
            if (picked >= 0)
            {
                SwitchMode(picked);
            }
        }

        private static float SegmentsWidth(string[] labels, int count)
        {
            float widest = 0f;
            for (int i = 0; i < count; i++)
            {
                widest = Mathf.Max(widest, CoreWidgets.Width(labels[i], GameFont.Tiny) + 22f);
            }
            return Mathf.Ceil(widest * count);
        }

        // ------------------------------------------------------------- choices

        private void DrawChoicesPanel()
        {
            Rect panelRect = choicesRect;
            if (panelRect.width <= 0f || panelRect.height <= 0f)
            {
                return;
            }

            Rect inner = CoreWidgets.Panel(panelRect, currentMode.Label(), ModeIconForSetting(currentMode));
            if (inner.width <= 0f || inner.height <= 0f)
            {
                return;
            }

            List<PrisonerInteractionModeDef> modes = GetExclusiveModes();
            if (modes.Count == 0)
            {
                CoreWidgets.Empty(inner, "PrisonerPanelRethemed.Interaction.NoModes".Translate());
                return;
            }

            List<ThingDef> raceList = null;
            if (currentMode == PrisonerInteractionSettingMode.ByRace
                || currentMode == PrisonerInteractionSettingMode.ByRaceAndGender)
            {
                raceList = GetRaces();
                if (raceList.Count == 0)
                {
                    CoreWidgets.Empty(inner, "PrisonerPanelRethemed.Interaction.NoRaces".Translate());
                    return;
                }
                EnsureRaceSelection(raceList);
            }

            float needed = NeededHeight(storage, raceList, inner.width);
            bool scroll = needed > inner.height + 0.5f;
            if (scroll)
            {
                needed = NeededHeight(storage, raceList, Mathf.Max(0f, inner.width - Theme.ScrollBarRoom));
                Rect view = Theme.BeginScroll(inner, ref contentScroll, needed);
                try
                {
                    DrawChoicesLayout(new Rect(view.x, view.y, view.width, needed), storage, raceList, modes);
                }
                finally
                {
                    Theme.EndScroll();
                }
                return;
            }

            DrawChoicesLayout(inner, storage, raceList, modes);
        }

        private float NeededHeight(InteractionSettingStorage store, List<ThingDef> raceList, float width)
        {
            switch (currentMode)
            {
                case PrisonerInteractionSettingMode.ByRace:
                {
                    ThingDef race = ResolveSelectedRace(raceList);
                    return RaceRowHeight + SectionGap
                        + PickerMinHeight(null, store.GetRaceInteractionMode(race));
                }
                case PrisonerInteractionSettingMode.ByGender:
                {
                    float male = PickerMinHeight("Male".Translate(), store.GetGenderInteractionMode(Gender.Male));
                    float female = PickerMinHeight("Female".Translate(), store.GetGenderInteractionMode(Gender.Female));
                    return GenderSectionsMinHeight(male, female, width);
                }
                case PrisonerInteractionSettingMode.ByRaceAndGender:
                {
                    ThingDef race = ResolveSelectedRace(raceList);
                    float male = PickerMinHeight("Male".Translate(), store.GetRaceGenderInteractionMode(race, Gender.Male));
                    float female = PickerMinHeight("Female".Translate(), store.GetRaceGenderInteractionMode(race, Gender.Female));
                    return RaceRowHeight + SectionGap + GenderSectionsMinHeight(male, female, width);
                }
                case PrisonerInteractionSettingMode.EqualTreatment:
                default:
                    return PickerMinHeight(null, store.GetDefaultInteractionMode());
            }
        }

        private static float GenderSectionsMinHeight(float male, float female, float width)
        {
            if (width >= TwoColumnMinWidth)
            {
                return Mathf.Max(male, female);
            }
            return male + SectionGap + female;
        }

        private static float PickerMinHeight(string heading, PrisonerInteractionModeDef current)
        {
            float height = MinPickerListHeight;
            if (!heading.NullOrEmpty())
            {
                height += HeadingHeight + 2f;
            }
            if (current == null)
            {
                height += NotSetHeight;
            }
            return height;
        }

        private ThingDef ResolveSelectedRace(List<ThingDef> list)
        {
            if (list == null || list.Count == 0)
            {
                return null;
            }
            if (selectedRace == null || !list.Contains(selectedRace))
            {
                selectedRace = list[0];
            }
            return selectedRace;
        }

        private void DrawChoicesLayout(Rect area, InteractionSettingStorage store, List<ThingDef> raceList,
            List<PrisonerInteractionModeDef> modes)
        {
            if (area.width <= 0f || area.height <= 0f)
            {
                return;
            }
            switch (currentMode)
            {
                case PrisonerInteractionSettingMode.ByRace:
                    DrawRaceAndPicker(area, store, raceList, modes);
                    break;
                case PrisonerInteractionSettingMode.ByGender:
                    DrawGenderSections(area, store, null, false, modes);
                    break;
                case PrisonerInteractionSettingMode.ByRaceAndGender:
                    DrawRaceAndGender(area, store, raceList, modes);
                    break;
                case PrisonerInteractionSettingMode.EqualTreatment:
                default:
                    DrawModePicker(area, null, store.GetDefaultInteractionMode(),
                        mode => store.SetDefaultInteractionMode(mode), ref defaultScroll, modes);
                    break;
            }
        }

        private void DrawRaceAndPicker(Rect area, InteractionSettingStorage store, List<ThingDef> raceList,
            List<PrisonerInteractionModeDef> modes)
        {
            Rect raceRow = new Rect(area.x, area.y, area.width, Mathf.Min(RaceRowHeight, area.height));
            DrawRaceSelector(raceRow, raceList);

            float pickerTop = raceRow.yMax + SectionGap;
            Rect pickerRect = new Rect(area.x, pickerTop, area.width, Mathf.Max(0f, area.yMax - pickerTop));
            ThingDef race = ResolveSelectedRace(raceList);
            DrawModePicker(pickerRect, null, store.GetRaceInteractionMode(race),
                mode => store.SetRaceInteractionMode(race, mode), ref raceScroll, modes);
        }

        private void DrawRaceAndGender(Rect area, InteractionSettingStorage store, List<ThingDef> raceList,
            List<PrisonerInteractionModeDef> modes)
        {
            Rect raceRow = new Rect(area.x, area.y, area.width, Mathf.Min(RaceRowHeight, area.height));
            DrawRaceSelector(raceRow, raceList);

            float sectionsTop = raceRow.yMax + SectionGap;
            Rect sectionsRect = new Rect(area.x, sectionsTop, area.width, Mathf.Max(0f, area.yMax - sectionsTop));
            DrawGenderSections(sectionsRect, store, ResolveSelectedRace(raceList), true, modes);
        }

        private void DrawGenderSections(Rect area, InteractionSettingStorage store, ThingDef race, bool byRaceAndGender,
            List<PrisonerInteractionModeDef> modes)
        {
            if (area.width <= 0f || area.height <= 0f)
            {
                return;
            }
            string maleHeading = "Male".Translate();
            string femaleHeading = "Female".Translate();

            PrisonerInteractionModeDef maleCurrent = byRaceAndGender
                ? store.GetRaceGenderInteractionMode(race, Gender.Male)
                : store.GetGenderInteractionMode(Gender.Male);
            PrisonerInteractionModeDef femaleCurrent = byRaceAndGender
                ? store.GetRaceGenderInteractionMode(race, Gender.Female)
                : store.GetGenderInteractionMode(Gender.Female);

            if (byRaceAndGender)
            {
                ThingDef localRace = race;
                Action<PrisonerInteractionModeDef> pickMale = mode => store.SetRaceGenderInteractionMode(localRace, Gender.Male, mode);
                Action<PrisonerInteractionModeDef> pickFemale = mode => store.SetRaceGenderInteractionMode(localRace, Gender.Female, mode);
                DrawGenderSplit(area, maleHeading, maleCurrent, pickMale, femaleHeading, femaleCurrent, pickFemale, modes,
                    ref raceGenderScrollMale, ref raceGenderScrollFemale);
            }
            else
            {
                Action<PrisonerInteractionModeDef> pickMale = mode => store.SetGenderInteractionMode(Gender.Male, mode);
                Action<PrisonerInteractionModeDef> pickFemale = mode => store.SetGenderInteractionMode(Gender.Female, mode);
                DrawGenderSplit(area, maleHeading, maleCurrent, pickMale, femaleHeading, femaleCurrent, pickFemale, modes,
                    ref genderScrollMale, ref genderScrollFemale);
            }
        }

        private void DrawGenderSplit(Rect area, string maleHeading, PrisonerInteractionModeDef maleCurrent,
            Action<PrisonerInteractionModeDef> pickMale, string femaleHeading, PrisonerInteractionModeDef femaleCurrent,
            Action<PrisonerInteractionModeDef> pickFemale, List<PrisonerInteractionModeDef> modes,
            ref Vector2 maleScroll, ref Vector2 femaleScroll)
        {
            if (area.width >= TwoColumnMinWidth)
            {
                float gap = SectionGap;
                float colWidth = Mathf.Floor((area.width - gap) / 2f);
                Rect left = new Rect(area.x, area.y, colWidth, area.height);
                Rect right = new Rect(left.xMax + gap, area.y, Mathf.Max(0f, area.width - colWidth - gap), area.height);
                DrawModePicker(left, maleHeading, maleCurrent, pickMale, ref maleScroll, modes);
                DrawModePicker(right, femaleHeading, femaleCurrent, pickFemale, ref femaleScroll, modes);
                return;
            }

            float maleMin = PickerMinHeight(maleHeading, maleCurrent);
            float femaleMin = PickerMinHeight(femaleHeading, femaleCurrent);
            float available = Mathf.Max(0f, area.height - SectionGap);
            float topHeight;
            if (available <= maleMin + femaleMin)
            {
                topHeight = maleMin;
            }
            else
            {
                topHeight = maleMin + (available - maleMin - femaleMin) * 0.5f;
            }
            topHeight = Mathf.Clamp(topHeight, 0f, available);

            Rect top = new Rect(area.x, area.y, area.width, topHeight);
            Rect bottom = new Rect(area.x, top.yMax + SectionGap, area.width,
                Mathf.Max(0f, area.yMax - top.yMax - SectionGap));
            DrawModePicker(top, maleHeading, maleCurrent, pickMale, ref maleScroll, modes);
            DrawModePicker(bottom, femaleHeading, femaleCurrent, pickFemale, ref femaleScroll, modes);
        }

        // --------------------------------------------------------- race selector

        private void DrawRaceSelector(Rect rect, List<ThingDef> raceList)
        {
            if (rect.width <= 0f || rect.height <= 0f || raceList == null || raceList.Count == 0)
            {
                return;
            }
            ThingDef selected = ResolveSelectedRace(raceList);
            if (selected == null)
            {
                return;
            }

            string label = selected.LabelCap;
            float buttonWidth = Mathf.Max(180f, CoreWidgets.ButtonWidth(label, true) + 24f);
            buttonWidth = Mathf.Min(buttonWidth, rect.width);
            Rect buttonRect = new Rect(rect.x, rect.y, buttonWidth, rect.height);

            if (!CoreWidgets.Button(buttonRect, label, CoreWidgets.Icon("person"), Theme.HighlightBlue,
                    tip: "PrisonerPanelRethemed.Interaction.ChooseRace".Translate()))
            {
                return;
            }

            List<ChoiceItem> items = new List<ChoiceItem>();
            for (int i = 0; i < raceList.Count; i++)
            {
                ThingDef race = raceList[i];
                ChoiceItem item = new ChoiceItem();
                item.label = race.LabelCap;
                item.icon = CoreWidgets.Icon("person");
                item.iconAsIs = true;
                item.accent = Theme.HighlightBlue;
                item.on = race == selected;
                item.action = delegate
                {
                    selectedRace = race;
                    ResetRaceScrolls();
                };
                items.Add(item);
            }

            List<ChoiceSection> sections = new List<ChoiceSection>();
            ChoiceSection section = new ChoiceSection();
            section.items = items;
            sections.Add(section);

            // Core 1.40.2 没有 ThemedMenu（那是 InspectorTabs 的内部类）；这里直接用 Core 的
            // 公开类型 ChoiceMenu + ChoiceSection + ChoiceItem，等价于 ThemedMenu.For 的选项单。
            ChoiceMenu menu = new ChoiceMenu("PrisonerPanelRethemed.Interaction.ChooseRace".Translate(),
                CoreWidgets.Icon("person"), () => sections);
            menu.SearchFrom = 13;
            menu.ShowFound = true;
            menu.CloseWhenAway = true;
            Failsafe.Later(delegate { Find.WindowStack.Add(menu); });
        }

        // ----------------------------------------------------------- mode picker

        private void DrawModePicker(Rect rect, string heading, PrisonerInteractionModeDef current,
            Action<PrisonerInteractionModeDef> onPick, ref Vector2 scroll, List<PrisonerInteractionModeDef> modes)
        {
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }

            float y = rect.y;
            if (!heading.NullOrEmpty())
            {
                Rect head = new Rect(rect.x, y, rect.width, HeadingHeight);
                CoreWidgets.HeadingStrip(head);
                CoreWidgets.Line(new Rect(head.x + 8f, head.y, Mathf.Max(0f, head.width - 16f), head.height),
                    heading, Theme.TextBright, GameFont.Tiny);
                y += HeadingHeight + 2f;
            }
            if (current == null)
            {
                Rect note = new Rect(rect.x + 2f, y, Mathf.Max(0f, rect.width - 4f), NotSetHeight);
                CoreWidgets.Line(note, "PrisonerPanelRethemed.Interaction.NotSet".Translate(), Theme.TextDim, GameFont.Tiny);
                y += NotSetHeight;
            }

            Rect listRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (listRect.height < RowHeight || listRect.width <= 40f)
            {
                return;
            }

            Rect view = Theme.BeginScroll(listRect, ref scroll, modes.Count * RowHeight);
            try
            {
                int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / RowHeight) - 1);
                int last = Mathf.Min(modes.Count - 1, Mathf.CeilToInt((scroll.y + listRect.height) / RowHeight));
                for (int i = first; i <= last; i++)
                {
                    PrisonerInteractionModeDef mode = modes[i];
                    Rect row = new Rect(view.x, i * RowHeight, view.width, RowHeight);
                    DrawModeRow(row, mode, mode == current, i, onPick);
                }
            }
            finally
            {
                Theme.EndScroll();
            }
        }

        private static void DrawModeRow(Rect row, PrisonerInteractionModeDef mode, bool chosen, int index,
            Action<PrisonerInteractionModeDef> onPick)
        {
            float hover = CoreWidgets.ListRow(row, chosen, index % 2 == 1, Theme.HighlightGreen);

            Rect iconRect = new Rect(row.x + 6f, Mathf.Round(row.center.y - 11f), 22f, 22f);
            CoreWidgets.IconSquare(iconRect, ModeIcon(mode), chosen ? Theme.HighlightGreen : Theme.HighlightGray);

            Rect tickRect = new Rect(row.xMax - 6f - 20f, Mathf.Round(row.center.y - 10f), 20f, 20f);
            float labelX = iconRect.xMax + 8f;
            float labelWidth = Mathf.Max(0f, tickRect.x - 8f - labelX);
            Rect labelRect = new Rect(labelX, row.y, labelWidth, row.height);
            Color labelColor = chosen ? CoreWidgets.TextOf(Theme.HighlightGreen) : Theme.TextBright;
            CoreWidgets.Line(labelRect, mode.LabelCap, labelColor, GameFont.Small, TextAnchor.MiddleLeft);

            CoreWidgets.TickFace(tickRect, chosen, Theme.HighlightGreen, hover, true, false, false, -1f);
            CoreWidgets.LazyTip(row, () => mode.LabelCap, () => mode.description ?? "");

            if (Widgets.ButtonInvisible(row))
            {
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
                if (onPick != null)
                {
                    onPick(mode);
                }
            }
        }

        // --------------------------------------------------------------- icons

        private static Texture ModeIcon(PrisonerInteractionModeDef mode)
        {
            if (mode == null)
            {
                return CoreWidgets.Icon("chats");
            }
            // GameIcons.For 对没有图标的 Def 返回 null（已核对 Core 源码，不会抛异常）。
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

        private static Texture ModeIconForSetting(PrisonerInteractionSettingMode mode)
        {
            switch (mode)
            {
                case PrisonerInteractionSettingMode.ByRace:
                    return CoreWidgets.Icon("users-three");
                case PrisonerInteractionSettingMode.ByGender:
                    return CoreWidgets.Icon("person");
                case PrisonerInteractionSettingMode.ByRaceAndGender:
                    return CoreWidgets.Icon("users");
                case PrisonerInteractionSettingMode.EqualTreatment:
                default:
                    return CoreWidgets.Icon("scales");
            }
        }
    }
}
