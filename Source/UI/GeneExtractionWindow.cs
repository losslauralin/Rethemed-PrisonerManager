using System;
using System.Collections.Generic;
using PrisonerPanelRethemed.Genes;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace PrisonerPanelRethemed.UI
{
    /// <summary>
    /// 图形化基因提取方案窗口：左侧可选基因卡片网格、右侧已选基因卡片网格，共用顶部搜索框。
    /// 窗口壳、面板、搜索框、卡片、底部栏全部走 UI Rethemed - Core；颜色和纹样每次绘制时
    /// 向 Theme / ThemeColors 读取，不缓存 Color，Era Looks 切换时代后立即跟随。
    /// </summary>
    public class GeneExtractionWindow : ThemedPopup
    {
        private const string GeneSearchControl = "PrisonerPanelRethemed_GeneSearch";

        // Failsafe 的部件名同时是翻译键：出错时 Core 设置页能用玩家语言列出是哪个部件挂了。
        private const string AvailablePart = "PrisonerPanelRethemed.Gene.AvailablePart";
        private const string SelectedPart = "PrisonerPanelRethemed.Gene.SelectedPart";

        private const float PanelGap = 6f;
        private const float MinPanelWidth = 200f;
        private const float MinCardWidth = 150f;
        private const float CardHeight = 84f;
        private const float CardGap = 6f;
        private const float ButtonGap = 6f;
        private const float IconSlotSize = 40f;
        private const float TitleActionSize = 24f;
        private const float TitleActionGap = 4f;

        private readonly Action availablePanelAction;
        private readonly Action selectedPanelAction;

        private Rect availablePanelRect;
        private Rect selectedPanelRect;

        private GeneExtractionStorage loadedStorage;
        private bool loaded;

        private List<GeneDef> allGenes = new List<GeneDef>();
        private List<GeneDef> selectedGenes = new List<GeneDef>();
        private readonly HashSet<GeneDef> selectedLookup = new HashSet<GeneDef>();

        // 每帧按搜索框过滤后的视图列表（复用，避免每帧分配）。
        private readonly List<GeneDef> filteredAvailable = new List<GeneDef>();
        private readonly List<GeneDef> filteredSelected = new List<GeneDef>();

        private string searchText = "";
        private Vector2 availableScroll;
        private Vector2 selectedScroll;

        public GeneExtractionWindow()
        {
            OpensWith(RevealLook.Rise);
            resizeable = true;
            onlyOneOfTypeAllowed = true;
            closeOnCancel = true;
            closeOnAccept = false;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;

            availablePanelAction = DrawAvailablePanel;
            selectedPanelAction = DrawSelectedPanel;

            Failsafe.Label(AvailablePart, AvailablePart);
            Failsafe.Label(SelectedPart, SelectedPart);
        }

        public override Vector2 InitialSize => new Vector2(1180f, 760f);

        public override void PreOpen()
        {
            base.PreOpen();
            // 每次打开都从存档数据重新读取一次，避免别的入口改过方案后显示旧值。
            loaded = false;
            loadedStorage = null;
        }

        protected override void Contents(Rect inRect)
        {
            // 玩家在 Core 设置里给本模组挑的纹样；没挑就跟着主题走。
            PatternDef own = ThemeColors.OwnWindowPattern();
            if (own == null)
            {
                DrawContents(inRect);
                return;
            }
            using (Theme.PatternScope(own,
                       Theme.ModPatternStrength(PrisonerPanelRethemedSettings.PackageId,
                           PrisonerPanelRethemedSettings.WindowPatternKey)))
            {
                DrawContents(inRect);
            }
        }

        private void DrawContents(Rect inRect)
        {
            Rect body = TitleBar(inRect, CoreWidgets.Icon("dna"),
                "PrisonerPanelRethemed.Gene.WindowTitle".Translate(), null, null);

            if (!ModsConfig.BiotechActive)
            {
                CoreWidgets.Empty(new Rect(body.x, body.y + 40f, body.width, 80f),
                    "PrisonerPanelRethemed.Gene.NoBiotech".Translate());
                return;
            }
            GeneExtractionStorage storage = GeneExtractionStorage.Instance;
            if (storage == null)
            {
                CoreWidgets.Empty(new Rect(body.x, body.y + 40f, body.width, 80f),
                    "PrisonerPanelRethemed.Gene.NoGame".Translate());
                return;
            }
            if (body.width <= 0f || body.height <= 0f)
            {
                return;
            }

            EnsureLoaded(storage);
            RefreshFiltered();

            Rect footer = CoreWidgets.Footer(body, out Rect rest);
            DrawFooter(footer, storage);

            if (rest.width <= 0f || rest.height < 60f)
            {
                return;
            }

            if (rest.width < MinPanelWidth * 2f + PanelGap)
            {
                // 窗口太窄：只保留「可选基因」一栏并提示拉宽窗口，避免两栏挤在一起看不清卡片。
                Rect hintRect = new Rect(rest.x, rest.y, rest.width, 18f);
                CoreWidgets.Line(hintRect, "PrisonerPanelRethemed.Gene.TooNarrow".Translate(),
                    Theme.TextFaint, GameFont.Tiny);
                Rect single = new Rect(rest.x, hintRect.yMax + 2f, rest.width,
                    Mathf.Max(0f, rest.height - hintRect.height - 2f));
                if (single.height <= 0f)
                {
                    return;
                }
                availablePanelRect = single;
                DrawGuarded(AvailablePart, availablePanelAction, single);
                return;
            }

            // 左 46% / 右 54%，两边都不小于 MinPanelWidth。
            float leftWidth = Mathf.Clamp(Mathf.Floor(rest.width * 0.46f), MinPanelWidth,
                rest.width - PanelGap - MinPanelWidth);
            availablePanelRect = new Rect(rest.x, rest.y, leftWidth, rest.height);
            selectedPanelRect = new Rect(availablePanelRect.xMax + PanelGap, rest.y,
                rest.width - leftWidth - PanelGap, rest.height);

            DrawGuarded(AvailablePart, availablePanelAction, availablePanelRect);
            DrawGuarded(SelectedPart, selectedPanelAction, selectedPanelRect);
        }

        /// <summary>
        /// 一个部件出错不应该把整个窗口关掉：ThemedPopup 已经在外面 Watch 了一圈，
        /// 所以这里用 Isolated 取出这块的异常，再告诉 Core 是哪个部件挂了（设置页可重载）。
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

        // ------------------------------------------------------------------ data

        private void EnsureLoaded(GeneExtractionStorage storage)
        {
            if (loaded && loadedStorage == storage)
            {
                return;
            }
            loaded = true;
            loadedStorage = storage;

            // 保持 DefDatabase 顺序（ExtractableGenes 已经按 AllDefs 过滤并保序）。
            allGenes = GeneExtractionService.ExtractableGenes();
            selectedGenes = new List<GeneDef>();
            selectedLookup.Clear();

            List<GeneDef> stored = storage.GetSelectedGenes();
            if (stored != null)
            {
                for (int i = 0; i < stored.Count; i++)
                {
                    GeneDef gene = stored[i];
                    if (gene == null || selectedLookup.Contains(gene))
                    {
                        continue;
                    }
                    selectedGenes.Add(gene);
                    selectedLookup.Add(gene);
                }
            }

            availableScroll = Vector2.zero;
            selectedScroll = Vector2.zero;
        }

        private static bool MatchesSearch(GeneDef gene, string filter)
        {
            if (gene == null)
            {
                return false;
            }
            if (filter.Length == 0)
            {
                return true;
            }
            // 与原版 Dialog_ManageGeneExtract.MatchesSearchCriteria 一致：label / description / defName。
            if (!gene.label.NullOrEmpty() && gene.label.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            if (!gene.description.NullOrEmpty() && gene.description.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            return !gene.defName.NullOrEmpty()
                && gene.defName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RefreshFiltered()
        {
            filteredAvailable.Clear();
            filteredSelected.Clear();

            string filter = (searchText ?? "").Trim();

            // 可选列表始终按 allGenes 顺序：allGenes 中不在已选里的那些。
            for (int i = 0; i < allGenes.Count; i++)
            {
                GeneDef gene = allGenes[i];
                if (gene == null || selectedLookup.Contains(gene) || !MatchesSearch(gene, filter))
                {
                    continue;
                }
                filteredAvailable.Add(gene);
            }

            for (int i = 0; i < selectedGenes.Count; i++)
            {
                GeneDef gene = selectedGenes[i];
                if (gene == null || !MatchesSearch(gene, filter))
                {
                    continue;
                }
                filteredSelected.Add(gene);
            }
        }

        private void AddGene(GeneDef gene)
        {
            if (gene == null || selectedLookup.Contains(gene))
            {
                return;
            }
            selectedGenes.Add(gene);
            selectedLookup.Add(gene);
            Persist();
            SoundDefOf.Click.PlayOneShotOnCamera();
        }

        private void RemoveGene(GeneDef gene)
        {
            if (gene == null || !selectedGenes.Remove(gene))
            {
                return;
            }
            selectedLookup.Remove(gene);
            Persist();
            SoundDefOf.Click.PlayOneShotOnCamera();
        }

        /// <summary>增删后立即写回存档数据（原版的 Save 按钮取消，改动即保存）。</summary>
        private void Persist()
        {
            GeneExtractionStorage storage = GeneExtractionStorage.Instance;
            if (storage == null)
            {
                return;
            }
            storage.SetSelectedGenes(new List<GeneDef>(selectedGenes));
        }

        // --------------------------------------------------------------- panels

        private void DrawAvailablePanel()
        {
            DoAvailablePanel(availablePanelRect);
        }

        private void DrawSelectedPanel()
        {
            DoSelectedPanel(selectedPanelRect);
        }

        private void DoAvailablePanel(Rect rect)
        {
            float searchWidth = CoreWidgets.TitleSearchWidth(rect.width);
            Rect titleBar;
            Rect inner = CoreWidgets.Panel(rect, "PrisonerPanelRethemed.Gene.Available".Translate(),
                CoreWidgets.Icon("dna"), out titleBar, searchWidth + 10f);

            Rect slot = CoreWidgets.TitleSlot(titleBar, titleBar.xMax - 10f, searchWidth);
            if (SearchField.Draw(slot, ref searchText, GeneSearchControl,
                    "PrisonerPanelRethemed.Gene.SearchHint".Translate(), null))
            {
                availableScroll = Vector2.zero;
                selectedScroll = Vector2.zero;
                // 搜索框可能刚改了文本，立刻重算，让左右两栏在同一帧里都按新文本过滤。
                RefreshFiltered();
            }

            DrawGeneGrid(inner, filteredAvailable, ref availableScroll, selectedColumn: false);
        }

        private void DoSelectedPanel(Rect rect)
        {
            string countLabel = "PrisonerPanelRethemed.Gene.SelectedCount".Translate(selectedGenes.Count);
            float countWidth = CoreWidgets.Width(countLabel, GameFont.Tiny) + 4f;
            string saveLabel = "PrisonerPanelRethemed.Gene.SaveTemplate".Translate();
            string saveTip = "PrisonerPanelRethemed.Gene.SaveTemplate.Tip".Translate();
            string loadLabel = "PrisonerPanelRethemed.Gene.LoadTemplate".Translate();
            string loadTip = "PrisonerPanelRethemed.Gene.LoadTemplate.Tip".Translate();

            // 标题右侧预留：两枚方案按钮 + 计数，互不重叠，窄面板也不挤占底栏。
            float toolsWidth = countWidth + 12f + TitleActionSize * 2f;
            Rect titleBar;
            Rect inner = CoreWidgets.Panel(rect, "PrisonerPanelRethemed.Gene.Selected".Translate(),
                CoreWidgets.Icon("check-circle"), out titleBar, toolsWidth);

            Rect countRect = new Rect(titleBar.xMax - 10f - countWidth, titleBar.y, countWidth, titleBar.height);
            CoreWidgets.Line(countRect, countLabel, Theme.TextDim, GameFont.Tiny, TextAnchor.MiddleRight);

            Rect loadRect = CoreWidgets.TitleSlot(titleBar,
                countRect.x - TitleActionGap, TitleActionSize);
            Rect saveRect = CoreWidgets.TitleSlot(titleBar,
                loadRect.x - TitleActionGap, TitleActionSize);

            if (CoreWidgets.IconButton(loadRect, CoreWidgets.FolderTex, loadLabel, loadTip,
                    false, Theme.HighlightBlue, true, 14f))
            {
                Find.WindowStack.Add(new GeneTemplateWindow(null, false, ApplyTemplate, saveMode: false));
            }
            if (CoreWidgets.IconButton(saveRect, CoreWidgets.Icon("floppy-disk"), saveLabel, saveTip,
                    false, Theme.HighlightGreen, true, 14f))
            {
                GeneExtractionStorage storage = GeneExtractionStorage.Instance;
                if (storage != null)
                {
                    Find.WindowStack.Add(new GeneTemplateWindow(
                        new List<GeneDef>(selectedGenes), storage.SkipStoredInBank, null, saveMode: true));
                }
            }

            DrawGeneGrid(inner, filteredSelected, ref selectedScroll, selectedColumn: true);
        }

        private void ApplyTemplate(GeneExtractionTemplate template)
        {
            if (template == null)
            {
                return;
            }
            List<GeneDef> resolved = template.ResolveGenes(out int missingCount);

            selectedGenes = new List<GeneDef>();
            selectedLookup.Clear();
            for (int i = 0; i < resolved.Count; i++)
            {
                GeneDef gene = resolved[i];
                if (gene == null || selectedLookup.Contains(gene))
                {
                    continue;
                }
                selectedGenes.Add(gene);
                selectedLookup.Add(gene);
            }

            GeneExtractionStorage storage = GeneExtractionStorage.Instance;
            if (storage != null)
            {
                storage.SetSelectedGenes(new List<GeneDef>(resolved));
                storage.SetSkipStoredInBank(template.skipStoredInBank);
            }

            availableScroll = Vector2.zero;
            selectedScroll = Vector2.zero;
            RefreshFiltered();

            if (missingCount > 0)
            {
                Messages.Message(
                    "PrisonerPanelRethemed.Gene.Templates.GenesMissing".Translate(missingCount),
                    MessageTypeDefOf.CautionInput, historical: false);
            }
            Messages.Message(
                "PrisonerPanelRethemed.Gene.Templates.Loaded".Translate(template.label ?? string.Empty),
                MessageTypeDefOf.PositiveEvent, historical: false);
        }

        // ------------------------------------------------------------ card grid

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

        private void DrawGeneGrid(Rect listRect, List<GeneDef> genes, ref Vector2 scroll, bool selectedColumn)
        {
            if (listRect.width <= 1f || listRect.height <= 1f)
            {
                return;
            }
            if (genes.Count == 0)
            {
                CoreWidgets.Empty(listRect, selectedColumn
                    ? "PrisonerPanelRethemed.Gene.NoneSelected".Translate()
                    : "PrisonerPanelRethemed.Gene.NoMatch".Translate());
                return;
            }

            // BeginScroll 需要先知道内容高度，但内容高度取决于 view.width（滚动条出现时会窄
            // Theme.ScrollBarRoom）。先按无滚动条宽度尝试：若放得下就没有滚动条，列数不变；
            // 放不下时滚动条会出现，按窄后的宽度重算列数和内容高度，两趟保持一致。
            float fullWidth = listRect.width;
            int columnsNoBar = ColumnsFor(fullWidth);
            float heightNoBar = ContentHeightFor(genes.Count, columnsNoBar);
            float contentHeight;
            if (heightNoBar <= listRect.height)
            {
                contentHeight = heightNoBar;
            }
            else
            {
                int columnsWithBar = ColumnsFor(Mathf.Max(0f, fullWidth - Theme.ScrollBarRoom));
                contentHeight = ContentHeightFor(genes.Count, columnsWithBar);
            }

            Rect view = Theme.BeginScroll(listRect, ref scroll, contentHeight);
            try
            {
                int columns = ColumnsFor(view.width);
                float cardWidth = Mathf.Floor((view.width - CardGap * (columns - 1)) / columns);
                if (cardWidth <= 1f)
                {
                    return;
                }
                int rowCount = Mathf.CeilToInt(genes.Count / (float)columns);
                float rowStride = CardHeight + CardGap;

                // 裁剪：按 scroll.y 只画可见行（上下各多画一行做缓冲）。网格几何与 Core 的
                // ChipGrid 类似，列数由实际 view.width 算出，滚动条出现/消失时不会错位。
                int firstRow = Mathf.Max(0, Mathf.FloorToInt(scroll.y / rowStride) - 1);
                int lastRow = Mathf.Min(rowCount - 1,
                    Mathf.CeilToInt((scroll.y + listRect.height) / rowStride));
                for (int row = firstRow; row <= lastRow; row++)
                {
                    for (int column = 0; column < columns; column++)
                    {
                        int index = row * columns + column;
                        if (index >= genes.Count)
                        {
                            break;
                        }
                        Rect cardRect = new Rect(view.x + column * (cardWidth + CardGap),
                            row * rowStride, cardWidth, CardHeight);
                        DoGeneCard(cardRect, genes[index], selectedColumn);
                    }
                }
            }
            finally
            {
                Theme.EndScroll();
            }
        }

        private void DoGeneCard(Rect rect, GeneDef gene, bool selectedColumn)
        {
            // 左栏是未选状态（蓝、未点亮），右栏是已选状态（绿、点亮）。
            bool on = selectedColumn;
            Color accent = on ? Theme.HighlightGreen : Theme.HighlightBlue;

            CoreWidgets.Card(rect, on: on, accent: accent);

            Rect iconSlot = new Rect(rect.x + 8f, Mathf.Round(rect.center.y - IconSlotSize / 2f),
                IconSlotSize, IconSlotSize);
            Texture icon = GameIcons.For(gene);
            if (icon == null)
            {
                icon = CoreWidgets.Icon("dna");
            }
            CoreWidgets.IconSquare(iconSlot, icon, accent);

            float nameX = iconSlot.xMax + 8f;
            float nameWidth = rect.xMax - 8f - nameX;
            if (nameWidth > 1f)
            {
                Rect nameRect = new Rect(nameX, rect.y, nameWidth, rect.height);
                CoreWidgets.Line(nameRect, gene.LabelCap,
                    on ? CoreWidgets.TextOf(accent) : Theme.TextBright);
            }

            CoreWidgets.LazyTip(rect, () => gene.LabelCap,
                () => string.IsNullOrEmpty(gene.DescriptionFull) ? (gene.description ?? "") : gene.DescriptionFull);

            if (Widgets.ButtonInvisible(rect))
            {
                if (selectedColumn)
                {
                    RemoveGene(gene);
                }
                else
                {
                    AddGene(gene);
                }
            }
        }

        // --------------------------------------------------------------- footer

        private void DrawFooter(Rect footer, GeneExtractionStorage storage)
        {
            bool running = storage.IsOpen();

            string doneLabel = "PrisonerPanelRethemed.Gene.Done".Translate();
            string clearLabel = "PrisonerPanelRethemed.Gene.Clear".Translate();
            string runLabel = running
                ? "PrisonerPanelRethemed.Gene.Stop".Translate()
                : "PrisonerPanelRethemed.Gene.Start".Translate();

            Texture runIcon = running ? CoreWidgets.Icon("pause") : CoreWidgets.Icon("play");
            Texture clearIcon = CoreWidgets.ResetTex;

            bool skipStored = storage.SkipStoredInBank;
            string skipLabel = "PrisonerPanelRethemed.Gene.SkipStored".Translate();
            string skipTip = "PrisonerPanelRethemed.Gene.SkipStored.Tip".Translate();

            float doneWidth = CoreWidgets.ButtonWidth(doneLabel, false);
            float clearWidth = CoreWidgets.ButtonWidth(clearLabel, true);
            float runWidth = CoreWidgets.ButtonWidth(runLabel, true);
            float skipWidth = CoreWidgets.ButtonWidth(skipLabel, true);

            // 从右往左排布，各按钮宽度由 CoreWidgets.ButtonWidth 量出，互不重叠。
            float cursor = footer.xMax;
            Rect doneRect = new Rect(cursor - doneWidth, footer.y, doneWidth, footer.height);
            cursor = doneRect.x - ButtonGap;
            Rect clearRect = new Rect(cursor - clearWidth, footer.y, clearWidth, footer.height);
            cursor = clearRect.x - ButtonGap;
            Rect runRect = new Rect(cursor - runWidth, footer.y, runWidth, footer.height);
            cursor = runRect.x - ButtonGap;
            Rect skipRect = new Rect(cursor - skipWidth, footer.y, skipWidth, footer.height);

            // 状态说明占按钮左侧剩余空间，文字过长时截断并可用 hover 看全文。
            string note;
            if (running)
            {
                int matchCount = GeneExtractionService.CountMatchingPrisoners(Find.CurrentMap, selectedGenes);
                int freeExtractors = GeneExtractionService.CountFreeExtractors(Find.CurrentMap);
                note = "PrisonerPanelRethemed.Gene.RunningNote".Translate(matchCount, freeExtractors);
            }
            else
            {
                note = "PrisonerPanelRethemed.Gene.StoppedNote".Translate(selectedGenes.Count);
            }
            if (selectedGenes.Count == 0)
            {
                note = note + "  " + "PrisonerPanelRethemed.Gene.SelectFirst".Translate();
            }
            CoreWidgets.FooterNote(footer, footer.x, skipRect.x - 10f, note, false);

            if (CoreWidgets.Button(skipRect, skipLabel, CoreWidgets.CheckTex, Theme.HighlightGreen,
                    enabled: true, tip: skipTip, on: skipStored))
            {
                storage.SetSkipStoredInBank(!skipStored);
                SoundDefOf.Click.PlayOneShotOnCamera();
            }

            bool hasSelection = selectedGenes.Count > 0;
            bool runEnabled = running || hasSelection;
            Color runAccent = running ? Theme.HighlightRed : Theme.HighlightGreen;
            if (CoreWidgets.Button(runRect, runLabel, runIcon, runAccent, enabled: runEnabled, raised: true))
            {
                if (running)
                {
                    storage.Close();
                }
                else
                {
                    storage.SetSelectedGenes(new List<GeneDef>(selectedGenes));
                    storage.Open();
                }
            }

            if (CoreWidgets.Button(clearRect, clearLabel, clearIcon, Theme.HighlightGray,
                    enabled: hasSelection))
            {
                selectedGenes.Clear();
                selectedLookup.Clear();
                storage.SetSelectedGenes(new List<GeneDef>());
                availableScroll = Vector2.zero;
                selectedScroll = Vector2.zero;
                RefreshFiltered();
            }

            if (CoreWidgets.Button(doneRect, doneLabel, null, Theme.HighlightBlue))
            {
                Close();
            }
        }
    }
}
