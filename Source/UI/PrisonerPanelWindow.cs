using System;
using System.Collections.Generic;
using PrisonerPanelRethemed.Genes;
using PrisonerPanelRethemed.Interaction;
using PrisonerPanelRethemed.Surgery;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed.UI
{
    /// <summary>
    /// 卡片式囚犯总览窗口：左侧网格卡片（每个囚犯一张），右侧详情与操作面板。
    /// 窗口壳、面板、搜索框、chip、卡片、侧栏、菜单全部走 UI Rethemed - Core；
    /// 颜色和纹样每次绘制时向 Theme / ThemeColors 读取，不缓存 Color。
    /// </summary>
    public partial class PrisonerPanelWindow : ThemedPopup
    {
        private const string CardsPart = "PrisonerPanelRethemed.Panel.Part.Cards";
        private const string DetailPart = "PrisonerPanelRethemed.Panel.Part.Detail";
        private const string PawnSearchControl = "PrisonerPanelRethemed_PawnSearch";

        private const float ToolRowHeight = 28f;
        private const float FilterRowHeight = 26f;
        private const float ToolGap = 4f;
        private const float SectionGap = 6f;
        private const float DetailOpenWidth = 360f;
        private const float MinCardsWidth = 260f;

        public enum PanelSort
        {
            Name,
            Resistance,
            Price,
            PrisonBreak,
            GeneMatch,
            Surgery
        }

        [Flags]
        private enum PanelFilter
        {
            None = 0,
            GeneMatch = 1,
            Bloodfeed = 2,
            HemogenFarm = 4,
            Breaking = 8,
            SurgeryPolicy = 16
        }

        private struct SortEntry
        {
            public Pawn Pawn;
            public string Name;
            public float Resistance;
            public float Price;
            public PrisonBreakInfo Break;
            public int GeneMatch;
            public string SurgeryLabel;
        }

        private Pawn selectedPawn;
        private string searchText = string.Empty;
        private Vector2 cardsScroll;
        private Vector2 detailScroll;
        private bool detailFolded;
        private PanelSort sort = PanelSort.Name;
        private bool sortDescending;
        private PanelFilter filters = PanelFilter.None;

        private float detailContentHeight;
        private Pawn detailPawn;

        private readonly List<Pawn> prisoners = new List<Pawn>();
        private readonly List<Pawn> shown = new List<Pawn>();
        private readonly List<SortEntry> sortEntries = new List<SortEntry>();

        private Pawn lastClickPawn;
        private float lastClickTime = -10f;

        private Rect cardsRect;
        private Rect detailRect;
        private Rect detailInnerRect;
        private readonly Action drawCardsAction;
        private readonly Action drawDetailAction;

        public PrisonerPanelWindow()
        {
            OpensWith(RevealLook.Rise);
            resizeable = true;
            onlyOneOfTypeAllowed = true;
            closeOnCancel = true;
            closeOnAccept = false;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;

            drawCardsAction = DrawCardsPart;
            drawDetailAction = DrawDetailPart;

            Failsafe.Label(CardsPart, CardsPart);
            Failsafe.Label(DetailPart, DetailPart);
        }

        public override Vector2 InitialSize => new Vector2(1260f, 820f);

        protected override void Contents(Rect inRect)
        {
            PatternDef own = ThemeColors.OwnWindowPattern();
            if (own == null)
            {
                DrawWindow(inRect);
                return;
            }
            using (Theme.PatternScope(own, Theme.ModPatternStrength(
                       PrisonerPanelRethemedSettings.PackageId,
                       PrisonerPanelRethemedSettings.WindowPatternKey)))
            {
                DrawWindow(inRect);
            }
        }

        private void DrawWindow(Rect inRect)
        {
            Rect body = TitleBar(inRect, CoreWidgets.Icon("lock"),
                "PrisonerPanelRethemed.Panel.WindowTitle".Translate(), null, null);
            if (body.width <= 0f || body.height <= 0f)
            {
                return;
            }
            if (Find.CurrentMap == null)
            {
                CoreWidgets.Empty(body, "PrisonerPanelRethemed.Panel.NoMap".Translate());
                return;
            }

            RefreshLists();

            float y = body.y;
            if (body.height >= ToolRowHeight)
            {
                DrawToolbar(new Rect(body.x, y, body.width, ToolRowHeight));
                y += ToolRowHeight + ToolGap;
            }
            if (body.yMax - y >= FilterRowHeight)
            {
                DrawFilterRow(new Rect(body.x, y, body.width, FilterRowHeight));
                y += FilterRowHeight + ToolGap;
            }

            Rect main = new Rect(body.x, y, body.width, Mathf.Max(0f, body.yMax - y));
            if (main.width < 40f || main.height < 40f)
            {
                return;
            }

            float detailWidth = SidePanel.Width(detailFolded, DetailOpenWidth);
            if (main.width - detailWidth - SectionGap < MinCardsWidth)
            {
                // 窗口太窄时放弃详情栏，卡片占满主体。
                cardsRect = main;
                DrawGuarded(CardsPart, drawCardsAction, cardsRect);
                return;
            }

            detailRect = new Rect(main.xMax - detailWidth, main.y, detailWidth, main.height);
            cardsRect = new Rect(main.x, main.y, main.width - detailWidth - SectionGap, main.height);

            Rect detailInner;
            Rect detailTitleBar;
            float toolsRight;
            if (SidePanel.Begin(detailRect, "PrisonerPanelRethemed.Panel.Details".Translate(),
                    CoreWidgets.Icon("user"), ref detailFolded, SidePanel.Side.Right,
                    out detailInner, out detailTitleBar, out toolsRight))
            {
                detailInnerRect = detailInner;
                DrawGuarded(DetailPart, drawDetailAction, detailRect);
            }

            DrawGuarded(CardsPart, drawCardsAction, cardsRect);
        }

        private static void DrawGuarded(string part, Action draw, Rect fallback)
        {
            if (Failsafe.Failed(part))
            {
                CoreWidgets.Empty(fallback, "PrisonerPanelRethemed.PartFailed".Translate());
                return;
            }
            string problem = Failsafe.Isolated(draw);
            if (problem != null)
            {
                Failsafe.Fail(part, problem);
            }
        }

        // ------------------------------------------------------------------ data

        private void RefreshLists()
        {
            prisoners.Clear();
            prisoners.AddRange(PrisonerQueries.AllPrisoners());

            if (selectedPawn != null && !prisoners.Contains(selectedPawn))
            {
                selectedPawn = null;
                detailScroll = Vector2.zero;
                detailContentHeight = 0f;
                detailPawn = null;
            }

            if (!ModsConfig.BiotechActive)
            {
                filters &= ~(PanelFilter.Bloodfeed | PanelFilter.HemogenFarm);
            }

            string filter = (searchText ?? string.Empty).Trim();
            shown.Clear();
            for (int i = 0; i < prisoners.Count; i++)
            {
                Pawn pawn = prisoners[i];
                if (pawn == null)
                {
                    continue;
                }
                if (!MatchesSearch(pawn, filter) || !PassesFilters(pawn))
                {
                    continue;
                }
                shown.Add(pawn);
            }
            SortShown();
        }

        private static bool MatchesSearch(Pawn pawn, string filter)
        {
            if (pawn == null)
            {
                return false;
            }
            if (filter.Length == 0)
            {
                return true;
            }
            if (ContainsIgnoreCase(pawn.LabelShortCap, filter)
                || ContainsIgnoreCase(pawn.LabelShort, filter)
                || ContainsIgnoreCase(pawn.KindLabel, filter)
                || (pawn.def != null && ContainsIgnoreCase(pawn.def.label, filter)))
            {
                return true;
            }
            TraitSet traitSet = pawn.story != null ? pawn.story.traits : null;
            List<Trait> traits = traitSet != null ? traitSet.allTraits : null;
            if (traits != null)
            {
                for (int i = 0; i < traits.Count; i++)
                {
                    Trait trait = traits[i];
                    if (trait == null)
                    {
                        continue;
                    }
                    if (ContainsIgnoreCase(trait.LabelCap, filter)
                        || (trait.def != null && ContainsIgnoreCase(trait.def.label, filter)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool ContainsIgnoreCase(string source, string filter)
        {
            return !source.NullOrEmpty()
                && source.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool PassesFilters(Pawn pawn)
        {
            if ((filters & PanelFilter.GeneMatch) != 0 && !MatchesFilter(pawn, PanelFilter.GeneMatch))
            {
                return false;
            }
            if ((filters & PanelFilter.Bloodfeed) != 0 && !MatchesFilter(pawn, PanelFilter.Bloodfeed))
            {
                return false;
            }
            if ((filters & PanelFilter.HemogenFarm) != 0 && !MatchesFilter(pawn, PanelFilter.HemogenFarm))
            {
                return false;
            }
            if ((filters & PanelFilter.Breaking) != 0 && !MatchesFilter(pawn, PanelFilter.Breaking))
            {
                return false;
            }
            if ((filters & PanelFilter.SurgeryPolicy) != 0 && !MatchesFilter(pawn, PanelFilter.SurgeryPolicy))
            {
                return false;
            }
            return true;
        }

        private int CountFilter(PanelFilter flag)
        {
            int count = 0;
            for (int i = 0; i < prisoners.Count; i++)
            {
                if (MatchesFilter(prisoners[i], flag))
                {
                    count++;
                }
            }
            return count;
        }

        private static bool MatchesFilter(Pawn pawn, PanelFilter flag)
        {
            if (pawn == null)
            {
                return false;
            }
            switch (flag)
            {
                case PanelFilter.GeneMatch:
                    return PrisonerQueries.MatchedGeneCount(pawn) > 0;
                case PanelFilter.Bloodfeed:
                    return PrisonerQueries.IsBloodfeedOn(pawn);
                case PanelFilter.HemogenFarm:
                    return PrisonerQueries.IsHemogenFarmOn(pawn);
                case PanelFilter.Breaking:
                    return PrisonerQueries.GetPrisonBreak(pawn).Breaking;
                case PanelFilter.SurgeryPolicy:
                    return HasSurgeryPolicy(pawn);
                default:
                    return true;
            }
        }

        private static bool HasSurgeryPolicy(Pawn pawn)
        {
            SurgeryPolicyStorage storage = SurgeryPolicyStorage.Instance;
            if (storage == null || pawn == null)
            {
                return false;
            }
            SurgeryPolicy policy = storage.GetPawnSurgeryPolicy(pawn);
            return policy != null && !storage.IsNonePolicy(policy);
        }

        private void SortShown()
        {
            sortEntries.Clear();
            for (int i = 0; i < shown.Count; i++)
            {
                Pawn pawn = shown[i];
                if (pawn == null)
                {
                    continue;
                }
                SortEntry entry = new SortEntry();
                entry.Pawn = pawn;
                entry.Name = NameOf(pawn);
                entry.Resistance = PrisonerQueries.ResistanceOf(pawn);
                entry.Price = PrisonerQueries.MarketValue(pawn);
                entry.Break = PrisonerQueries.GetPrisonBreak(pawn);
                entry.GeneMatch = ModsConfig.BiotechActive ? PrisonerQueries.MatchedGeneCount(pawn) : 0;
                entry.SurgeryLabel = PrisonerQueries.SurgeryPolicyLabel(pawn) ?? string.Empty;
                sortEntries.Add(entry);
            }
            sortEntries.Sort(CompareEntries);

            shown.Clear();
            for (int i = 0; i < sortEntries.Count; i++)
            {
                Pawn pawn = sortEntries[i].Pawn;
                if (pawn != null)
                {
                    shown.Add(pawn);
                }
            }
        }

        private int CompareEntries(SortEntry a, SortEntry b)
        {
            int cmp;
            switch (sort)
            {
                case PanelSort.Resistance:
                    cmp = CompareFloat(a.Resistance, b.Resistance);
                    break;
                case PanelSort.Price:
                    cmp = CompareFloat(a.Price, b.Price);
                    break;
                case PanelSort.PrisonBreak:
                    cmp = ComparePrisonBreak(a.Break, b.Break);
                    break;
                case PanelSort.GeneMatch:
                    cmp = a.GeneMatch.CompareTo(b.GeneMatch);
                    break;
                case PanelSort.Surgery:
                    cmp = string.Compare(a.SurgeryLabel ?? string.Empty, b.SurgeryLabel ?? string.Empty,
                        StringComparison.CurrentCultureIgnoreCase);
                    break;
                default:
                    cmp = string.Compare(a.Name ?? string.Empty, b.Name ?? string.Empty,
                        StringComparison.CurrentCultureIgnoreCase);
                    break;
            }
            if (sortDescending)
            {
                cmp = -cmp;
            }
            if (cmp == 0)
            {
                cmp = string.Compare(a.Name ?? string.Empty, b.Name ?? string.Empty,
                    StringComparison.CurrentCultureIgnoreCase);
            }
            return cmp;
        }

        private static int ComparePrisonBreak(PrisonBreakInfo a, PrisonBreakInfo b)
        {
            int rankA = a.Breaking ? 0 : (a.Never ? 2 : 1);
            int rankB = b.Breaking ? 0 : (b.Never ? 2 : 1);
            if (rankA != rankB)
            {
                return rankA.CompareTo(rankB);
            }
            if (rankA == 1)
            {
                return CompareFloat(a.Days, b.Days);
            }
            return 0;
        }

        private static int CompareFloat(float a, float b)
        {
            if (a < b)
            {
                return -1;
            }
            if (a > b)
            {
                return 1;
            }
            return 0;
        }

        private static string NameOf(Pawn pawn)
        {
            if (pawn == null)
            {
                return string.Empty;
            }
            return pawn.LabelShortCap ?? pawn.LabelShort ?? string.Empty;
        }

        private void SelectPawn(Pawn pawn)
        {
            if (selectedPawn == pawn)
            {
                return;
            }
            selectedPawn = pawn;
            detailScroll = Vector2.zero;
            detailContentHeight = 0f;
            detailPawn = null;
        }

        // --------------------------------------------------------------- toolbar

        private void DrawToolbar(Rect rect)
        {
            float y = rect.y;
            float h = rect.height;

            string geneLabel = "PrisonerPanelRethemed.Panel.GenePolicy".Translate();
            string surgeryLabel = "PrisonerPanelRethemed.Panel.SurgeryPolicies".Translate();
            string interactionLabel = "PrisonerPanelRethemed.Panel.InteractionDefaults".Translate();
            float wGene = CoreWidgets.ButtonWidth(geneLabel, true);
            float wSurgery = CoreWidgets.ButtonWidth(surgeryLabel, true);
            float wInteraction = CoreWidgets.ButtonWidth(interactionLabel, true);
            float leftTotal = wGene + wSurgery + wInteraction + ToolGap * 2f;

            string sortLabel = "PrisonerPanelRethemed.Panel.Sort".Translate() + ": " + SortLabel(sort);
            float dirWidth = 28f;
            float sortWidth = Mathf.Min(CoreWidgets.ButtonWidth(sortLabel, true), Mathf.Max(80f, rect.width * 0.3f));
            float searchWidth = Mathf.Clamp(
                rect.width - leftTotal - sortWidth - dirWidth - ToolGap * 4f, 0f, 280f);
            if (searchWidth < 110f)
            {
                searchWidth = 0f;
            }

            float cursor = rect.xMax;
            Rect dirRect = new Rect(cursor - dirWidth, y, dirWidth, h);
            cursor = dirRect.x - ToolGap;
            Rect sortRect = new Rect(cursor - sortWidth, y, sortWidth, h);
            cursor = sortRect.x - ToolGap;
            if (searchWidth > 0f)
            {
                Rect searchRect = new Rect(cursor - searchWidth, y, searchWidth, h);
                if (SearchField.Draw(searchRect, ref searchText, PawnSearchControl,
                        "PrisonerPanelRethemed.Panel.SearchHint".Translate(), shown.Count.ToString()))
                {
                    cardsScroll = Vector2.zero;
                    RefreshLists();
                }
                cursor = searchRect.x - ToolGap;
            }

            Texture sortIcon = sortDescending
                ? CoreWidgets.Icon("sort-descending")
                : CoreWidgets.Icon("sort-ascending");
            if (CoreWidgets.Button(sortRect, sortLabel, sortIcon, Theme.HighlightBlue, true))
            {
                OpenSortMenu();
            }

            Texture dirIcon = sortDescending
                ? CoreWidgets.Icon("sort-ascending")
                : CoreWidgets.Icon("sort-descending");
            string dirTip = sortDescending
                ? "PrisonerPanelRethemed.Panel.SortAsc".Translate()
                : "PrisonerPanelRethemed.Panel.SortDesc".Translate();
            if (CoreWidgets.IconButton(dirRect, dirIcon, dirTip, null, false, Theme.HighlightBlue, true, 16f))
            {
                sortDescending = !sortDescending;
                cardsScroll = Vector2.zero;
                RefreshLists();
            }

            GeneExtractionStorage geneStorage = GeneExtractionStorage.Instance;
            bool running = geneStorage != null && geneStorage.IsOpen();
            Color geneAccent = running ? Theme.HighlightGreen : Theme.HighlightBlue;

            float x = rect.x;
            float limit = Mathf.Max(rect.x, cursor);

            float remaining = limit - x;
            if (remaining >= 44f)
            {
                float w = Mathf.Min(wGene, remaining);
                if (CoreWidgets.Button(new Rect(x, y, w, h), geneLabel, CoreWidgets.Icon("dna"),
                        geneAccent, true, null, GameFont.Small, null, running))
                {
                    ToggleGenePolicyWindow();
                }
                x += w + ToolGap;
            }

            remaining = limit - x;
            if (remaining >= 44f)
            {
                float w = Mathf.Min(wSurgery, remaining);
                if (CoreWidgets.Button(new Rect(x, y, w, h), surgeryLabel, CoreWidgets.Icon("syringe"),
                        Theme.HighlightBlue, true))
                {
                    Find.WindowStack.Add(new SurgeryPolicyWindow());
                }
                x += w + ToolGap;
            }

            remaining = limit - x;
            if (remaining >= 44f)
            {
                float w = Mathf.Min(wInteraction, remaining);
                if (CoreWidgets.Button(new Rect(x, y, w, h), interactionLabel, CoreWidgets.Icon("chats"),
                        Theme.HighlightBlue, true))
                {
                    Find.WindowStack.Add(new InteractionDefaultsWindow());
                }
            }
        }

        private string SortLabel(PanelSort value)
        {
            switch (value)
            {
                case PanelSort.Resistance:
                    return "PrisonerPanelRethemed.Panel.Sort.Resistance".Translate();
                case PanelSort.Price:
                    return "PrisonerPanelRethemed.Panel.Sort.Price".Translate();
                case PanelSort.PrisonBreak:
                    return "PrisonerPanelRethemed.Panel.Sort.PrisonBreak".Translate();
                case PanelSort.GeneMatch:
                    return "PrisonerPanelRethemed.Panel.Sort.GeneMatch".Translate();
                case PanelSort.Surgery:
                    return "PrisonerPanelRethemed.Panel.Sort.Surgery".Translate();
                default:
                    return "PrisonerPanelRethemed.Panel.Sort.Name".Translate();
            }
        }

        private void OpenSortMenu()
        {
            PanelSort[] values =
            {
                PanelSort.Name,
                PanelSort.Resistance,
                PanelSort.Price,
                PanelSort.PrisonBreak,
                PanelSort.GeneMatch,
                PanelSort.Surgery
            };
            List<ThemedMenuOption> options = new List<ThemedMenuOption>();
            for (int i = 0; i < values.Length; i++)
            {
                PanelSort local = values[i];
                options.Add(new ThemedMenuOption
                {
                    label = SortLabel(local),
                    icon = CoreWidgets.Icon("sort-ascending"),
                    iconColor = Theme.HighlightBlue,
                    selected = sort == local,
                    action = delegate
                    {
                        sort = local;
                        cardsScroll = Vector2.zero;
                        RefreshLists();
                    }
                });
            }
            Failsafe.Later(delegate
            {
                Find.WindowStack.Add(ThemedMenu.For("PrisonerPanelRethemed.Panel.Sort".Translate(), options));
            });
        }

        private static void ToggleGenePolicyWindow()
        {
            GeneExtractionWindow open = Find.WindowStack.WindowOfType<GeneExtractionWindow>();
            if (open != null)
            {
                open.Close();
                return;
            }
            Find.WindowStack.Add(new GeneExtractionWindow());
        }

        private void DrawFilterRow(Rect rect)
        {
            float y = rect.y;
            float h = rect.height;

            string stripLabel = "PrisonerPanelRethemed.Panel.StripAll".Translate();
            string unstripLabel = "PrisonerPanelRethemed.Panel.UnstripAll".Translate();
            float wStrip = CoreWidgets.ButtonWidth(stripLabel, true);
            float wUnstrip = CoreWidgets.ButtonWidth(unstripLabel, true);
            bool compact = wStrip + wUnstrip + ToolGap > rect.width * 0.5f;
            float chipsRight;

            if (compact)
            {
                float bw = Mathf.Min(26f, h);
                Rect unstripRect = new Rect(rect.xMax - bw, y, bw, h);
                Rect stripRect = new Rect(unstripRect.x - ToolGap - bw, y, bw, h);
                if (CoreWidgets.IconButton(stripRect, CoreWidgets.Icon("t-shirt"), stripLabel,
                        "PrisonerPanelRethemed.Panel.StripAll.Tip".Translate(), false,
                        Theme.HighlightBlue, true, 14f))
                {
                    PrisonerQueries.StripAll(shown);
                }
                if (CoreWidgets.IconButton(unstripRect, CoreWidgets.Icon("x-circle"), unstripLabel,
                        "PrisonerPanelRethemed.Panel.UnstripAll.Tip".Translate(), false,
                        Theme.HighlightGray, true, 14f))
                {
                    PrisonerQueries.ClearAllStrips(shown);
                }
                chipsRight = stripRect.x - 8f;
            }
            else
            {
                Rect unstripRect = new Rect(rect.xMax - wUnstrip, y, wUnstrip, h);
                Rect stripRect = new Rect(unstripRect.x - ToolGap - wStrip, y, wStrip, h);
                if (CoreWidgets.Button(stripRect, stripLabel, CoreWidgets.Icon("t-shirt"),
                        Theme.HighlightBlue, true, "PrisonerPanelRethemed.Panel.StripAll.Tip".Translate()))
                {
                    PrisonerQueries.StripAll(shown);
                }
                if (CoreWidgets.Button(unstripRect, unstripLabel, CoreWidgets.Icon("x-circle"),
                        Theme.HighlightGray, true, "PrisonerPanelRethemed.Panel.UnstripAll.Tip".Translate()))
                {
                    PrisonerQueries.ClearAllStrips(shown);
                }
                chipsRight = stripRect.x - 8f;
            }

            bool changed = false;
            float chipX = rect.x;
            chipX = DrawFilterChip(chipX, y, h, chipsRight, PanelFilter.GeneMatch,
                "PrisonerPanelRethemed.Panel.Filter.GeneMatch".Translate(),
                CountFilter(PanelFilter.GeneMatch), "dna",
                "PrisonerPanelRethemed.Panel.Filter.GeneMatch.Tip".Translate(), ref changed);
            if (ModsConfig.BiotechActive)
            {
                chipX = DrawFilterChip(chipX, y, h, chipsRight, PanelFilter.Bloodfeed,
                    "PrisonerPanelRethemed.Panel.Filter.Bloodfeed".Translate(),
                    CountFilter(PanelFilter.Bloodfeed), "drop",
                    "PrisonerPanelRethemed.Panel.Filter.Bloodfeed.Tip".Translate(), ref changed);
                chipX = DrawFilterChip(chipX, y, h, chipsRight, PanelFilter.HemogenFarm,
                    "PrisonerPanelRethemed.Panel.Filter.HemogenFarm".Translate(),
                    CountFilter(PanelFilter.HemogenFarm), "test-tube",
                    "PrisonerPanelRethemed.Panel.Filter.HemogenFarm.Tip".Translate(), ref changed);
            }
            chipX = DrawFilterChip(chipX, y, h, chipsRight, PanelFilter.Breaking,
                "PrisonerPanelRethemed.Panel.Filter.Breaking".Translate(),
                CountFilter(PanelFilter.Breaking), "door",
                "PrisonerPanelRethemed.Panel.Filter.Breaking.Tip".Translate(), ref changed);
            DrawFilterChip(chipX, y, h, chipsRight, PanelFilter.SurgeryPolicy,
                "PrisonerPanelRethemed.Panel.Filter.SurgeryPolicy".Translate(),
                CountFilter(PanelFilter.SurgeryPolicy), "syringe",
                "PrisonerPanelRethemed.Panel.Filter.SurgeryPolicy.Tip".Translate(), ref changed);

            if (changed)
            {
                cardsScroll = Vector2.zero;
                RefreshLists();
            }
        }

        private float DrawFilterChip(float x, float y, float h, float maxRight, PanelFilter flag,
            string label, int count, string iconName, string tip, ref bool changed)
        {
            Texture icon = CoreWidgets.Icon(iconName);
            float wanted = FilterChipWidth(label, icon != null, count);
            float available = maxRight - x;
            if (available < 40f)
            {
                return x;
            }
            float width = Mathf.Min(wanted, available);
            Rect rect = new Rect(x, y, width, h);
            bool active = (filters & flag) != 0;
            Color accent = Theme.HighlightGreen;
            ChipState state = active ? ChipState.Include : ChipState.Off;
            Color iconColor = active ? CoreWidgets.TextOf(accent) : Theme.TextDim;
            if (CoreWidgets.Chip(rect, label, state, accent, count, tip, icon, iconColor))
            {
                filters ^= flag;
                changed = true;
            }
            return rect.xMax + ToolGap;
        }

        private static float FilterChipWidth(string label, bool hasIcon, int count)
        {
            float width = 14f + CoreWidgets.Width(label, GameFont.Small) + (hasIcon ? 21f : 0f);
            if (count >= 0)
            {
                width += CoreWidgets.Width(count.ToString(), GameFont.Tiny) + 6f;
            }
            return Mathf.Ceil(width);
        }
    }
}
