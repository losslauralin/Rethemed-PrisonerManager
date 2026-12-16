using System;
using System.Collections.Generic;
using PrisonerPanelRethemed.Compat;
using PrisonerPanelRethemed.Surgery;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace PrisonerPanelRethemed.UI
{
    /// <summary>
    /// Surgery policy editor: policy list on the left, policy editor (selected operations
    /// and the searchable operation list) on the right. Built on UI Rethemed - Core.
    /// </summary>
    public class SurgeryPolicyWindow : ThemedPopup
    {
        private const string PoliciesPart = "PrisonerPanelRethemed.Surgery.Part.Policies";
        private const string EditorPart = "PrisonerPanelRethemed.Surgery.Part.Editor";
        private const string SelectedPart = "PrisonerPanelRethemed.Surgery.Part.Selected";
        private const string OperationsPart = "PrisonerPanelRethemed.Surgery.Part.Operations";

        private const string PolicyNameControl = "PrisonerPanelRethemed_PolicyName";
        private const string SurgerySearchControl = "PrisonerPanelRethemed_SurgerySearch";

        private const float PolicyPanelMaxWidth = 230f;
        private const float PolicyPanelMinWidth = 150f;
        private const float PolicyRowHeight = 34f;
        private const float SelectedRowHeight = 42f;
        private const float OperationRowHeight = 44f;
        private const float PanelGap = 6f;
        private const float ToolHeight = 28f;
        private const float ToolGap = 4f;
        private const float FilterBarHeight = 24f;
        private const float NoteHeight = 18f;
        private const float PreviewMinBodyWidth = 760f;
        private const float PreviewMinWidth = 210f;
        private const float PreviewMaxWidth = 260f;

        private SurgeryPolicy selectedPolicy;
        private Vector2 policyScroll;
        private Vector2 selectedScroll;
        private Vector2 operationsScroll;

        private string renameBuffer = string.Empty;
        private int renameForPolicyId = int.MinValue;

        private string searchText = string.Empty;
        private string modFilter;
        private BodyPartDef partFilter;

        private ThingDef builtRace;
        private List<SurgeryOptionEntry> entries = new List<SurgeryOptionEntry>();
        private readonly List<SurgeryOptionEntry> shownEntries = new List<SurgeryOptionEntry>();
        private string shownFilterKey;

        // 预览用纸娃娃：每个种族一个生成的预览 pawn（不 spawn、不入地图），生成失败则记住失败。
        private readonly Dictionary<ThingDef, Pawn> previewPawns = new Dictionary<ThingDef, Pawn>();
        private readonly HashSet<ThingDef> previewPawnFailed = new HashSet<ThingDef>();
        private RecipeDef hoveredRecipe;
        private BodyPartRecord hoveredPart;
        private bool previewHoveredThisFrame;
        private RecipeDef previewRecipe;
        private BodyPartRecord previewPart;

        private readonly string[] applyModeLabels = new string[3];


        private struct ToolWidths
        {
            public float Name;
            public float Race;
            public float Segments;
            public float Save;
            public float Load;
            public float Delete;
        }

        private sealed class ToolFlow
        {
            private readonly float startX;
            private readonly float startY;
            private readonly float maxWidth;
            private readonly float gap;
            private float x;
            private float y;
            private float rowHeight;

            public ToolFlow(float startX, float startY, float maxWidth, float gap)
            {
                this.startX = startX;
                this.startY = startY;
                this.maxWidth = Mathf.Max(0f, maxWidth);
                this.gap = gap;
                x = startX;
                y = startY;
            }

            public float Height => y + rowHeight - startY;

            public Rect Next(float width, float height)
            {
                if (rowHeight > 0f && x > startX && x + width > startX + maxWidth)
                {
                    x = startX;
                    y += rowHeight + gap;
                    rowHeight = 0f;
                }
                float available = Mathf.Max(0f, startX + maxWidth - x);
                float w = Mathf.Min(width, available);
                Rect rect = new Rect(x, y, w, height);
                x = rect.xMax + gap;
                if (height > rowHeight)
                {
                    rowHeight = height;
                }
                return rect;
            }
        }

        public SurgeryPolicyWindow()
        {
            OpensWith(RevealLook.Rise);
            resizeable = true;
            onlyOneOfTypeAllowed = true;
            closeOnCancel = true;
            closeOnAccept = false;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;

            Failsafe.Label(PoliciesPart, PoliciesPart);
            Failsafe.Label(EditorPart, EditorPart);
            Failsafe.Label(SelectedPart, SelectedPart);
            Failsafe.Label(OperationsPart, OperationsPart);
        }

        public override Vector2 InitialSize => new Vector2(1280f, 800f);

        public override void PostClose()
        {
            base.PostClose();
            SurgeryPolicyStorage storage = SurgeryPolicyStorage.Instance;
            if (storage != null)
            {
                storage.RefreshDirtyPolicies();
            }
        }

        protected override void Contents(Rect inRect)
        {
            SurgeryPolicyStorage storage = SurgeryPolicyStorage.Instance;
            if (storage == null)
            {
                Rect body = TitleBar(inRect, CoreWidgets.Icon("syringe"),
                    "PrisonerPanelRethemed.Surgery.WindowTitle".Translate(), null, null);
                CoreWidgets.Empty(body, "PrisonerPanelRethemed.Surgery.NoGame".Translate());
                return;
            }

            PatternDef own = ThemeColors.OwnWindowPattern();
            if (own == null)
            {
                DrawWindow(inRect, storage);
                return;
            }
            using (Theme.PatternScope(own, Theme.ModPatternStrength(
                       PrisonerPanelRethemedSettings.PackageId,
                       PrisonerPanelRethemedSettings.WindowPatternKey)))
            {
                DrawWindow(inRect, storage);
            }
        }

        private void DrawWindow(Rect inRect, SurgeryPolicyStorage storage)
        {
            Rect body = TitleBar(inRect, CoreWidgets.Icon("syringe"),
                "PrisonerPanelRethemed.Surgery.WindowTitle".Translate(), null, null);
            if (body.width <= 0f || body.height <= 0f)
            {
                return;
            }

            EnsureSelection(storage);

            float leftWidth = Mathf.Clamp(Mathf.Floor(body.width * 0.22f), PolicyPanelMinWidth, PolicyPanelMaxWidth);
            if (leftWidth > body.width)
            {
                leftWidth = body.width;
            }
            Rect policiesRect = new Rect(body.x, body.y, leftWidth, body.height);
            DrawGuarded(PoliciesPart, () => DrawPoliciesPanel(policiesRect, storage), policiesRect);

            float rightX = policiesRect.xMax + PanelGap;
            float rightWidth = body.xMax - rightX;
            if (rightWidth < 140f)
            {
                return;
            }
            Rect editorRect = new Rect(rightX, body.y, rightWidth, body.height);
            DrawGuarded(EditorPart, () => DrawEditorPanel(editorRect, storage), editorRect);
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

        private void EnsureSelection(SurgeryPolicyStorage storage)
        {
            List<SurgeryPolicy> policies = storage.GetAllSurgeryPolicy();
            if (selectedPolicy != null && ContainsPolicy(policies, selectedPolicy))
            {
                return;
            }
            SurgeryPolicy fallback = storage.GetDefaultPolicy();
            if (fallback == null || !ContainsPolicy(policies, fallback))
            {
                fallback = storage.NonePolicy;
            }
            if ((fallback == null || !ContainsPolicy(policies, fallback)) && policies != null && policies.Count > 0)
            {
                fallback = policies[0];
            }
            selectedPolicy = fallback;
            renameForPolicyId = int.MinValue;
            renameBuffer = string.Empty;
            selectedScroll = Vector2.zero;
            ResetPreviewHighlight();
        }

        private static bool ContainsPolicy(List<SurgeryPolicy> policies, SurgeryPolicy policy)
        {
            if (policies == null || policy == null)
            {
                return false;
            }
            for (int i = 0; i < policies.Count; i++)
            {
                if (ReferenceEquals(policies[i], policy))
                {
                    return true;
                }
            }
            return false;
        }

        private void SelectPolicy(SurgeryPolicy policy)
        {
            if (ReferenceEquals(policy, selectedPolicy))
            {
                return;
            }
            selectedPolicy = policy;
            renameForPolicyId = int.MinValue;
            renameBuffer = string.Empty;
            selectedScroll = Vector2.zero;
            ResetPreviewHighlight();
        }

        private void EnsureEntries(ThingDef race)
        {
            if (ReferenceEquals(builtRace, race))
            {
                return;
            }
            builtRace = race;
            entries = SurgeryRecipeIndex.Build(race);
            shownFilterKey = null;
            operationsScroll = Vector2.zero;
            ResetPreviewHighlight();
            if (partFilter != null)
            {
                bool found = false;
                foreach (BodyPartRecord part in BodyPartUtils.GetAllBodyPartsForRace(race))
                {
                    if (part != null && part.def == partFilter)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    partFilter = null;
                }
            }
        }

        private void RefreshShown(ThingDef race)
        {
            string key = (race != null ? race.defName : string.Empty)
                + "|" + (searchText ?? string.Empty)
                + "|" + (modFilter == null ? "\u0001" : modFilter)
                + "|" + (partFilter == null ? "\u0001" : partFilter.defName);
            if (key == shownFilterKey)
            {
                return;
            }
            shownFilterKey = key;
            shownEntries.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                SurgeryOptionEntry entry = entries[i];
                if (SurgeryOperationList.MatchesFilters(entry, searchText, modFilter, partFilter))
                {
                    shownEntries.Add(entry);
                }
            }
            operationsScroll = Vector2.zero;
        }

        private void FillApplyModeLabels()
        {
            applyModeLabels[0] = SurgeryApplyMode.ReplaceAll.Label();
            applyModeLabels[1] = SurgeryApplyMode.Append.Label();
            applyModeLabels[2] = SurgeryApplyMode.PartialUpdate.Label();
        }

        private void ResetPreviewHighlight()
        {
            hoveredRecipe = null;
            hoveredPart = null;
            previewHoveredThisFrame = false;
            previewRecipe = null;
            previewPart = null;
        }

        // ------------------------------------------------------- preview pawn

        private static PawnKindDef FindPreviewKind(ThingDef race)
        {
            if (race == null)
            {
                return null;
            }
            PawnKindDef fallback = null;
            List<PawnKindDef> kinds = DefDatabase<PawnKindDef>.AllDefsListForReading;
            for (int i = 0; i < kinds.Count; i++)
            {
                PawnKindDef kind = kinds[i];
                if (kind == null || kind.race != race || kind.RaceProps == null
                    || !kind.RaceProps.Humanlike)
                {
                    continue;
                }
                if (kind is CreepJoinerFormKindDef || kind.mutant != null)
                {
                    if (fallback == null)
                    {
                        fallback = kind;
                    }
                    continue;
                }
                return kind;
            }
            return fallback;
        }

        /// <summary>
        /// 取（或惰性生成）一个用于预览的该种族 humanlike pawn。
        /// 不 spawn、不入地图、不打架；生成失败记入失败集合，本会话不再重试。
        /// </summary>
        private Pawn ResolvePreviewPawn(ThingDef race)
        {
            if (race == null || !NiceHealthTabCompat.CanShowRace(race))
            {
                return null;
            }
            Pawn cached;
            if (previewPawns.TryGetValue(race, out cached))
            {
                return cached;
            }
            if (previewPawnFailed.Contains(race))
            {
                return null;
            }
            Pawn generated = null;
            try
            {
                PawnKindDef kind = FindPreviewKind(race);
                if (kind != null)
                {
                    PawnGenerationRequest request = new PawnGenerationRequest(
                        kind,
                        faction: null,
                        context: PawnGenerationContext.NonPlayer,
                        forceGenerateNewPawn: true,
                        canGeneratePawnRelations: false,
                        forceNoIdeo: true,
                        dontGiveWeapon: true,
                        forceNoGear: true);
                    Rand.PushState(race.defName != null ? race.defName.GetHashCode() : 0);
                    try
                    {
                        generated = PawnGenerator.GeneratePawn(request);
                    }
                    finally
                    {
                        Rand.PopState();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[PrisonerPanelRethemed] Couldn't generate a surgery preview pawn for "
                    + (race.defName ?? "?") + ": " + ex.Message, 0x50507650);
                generated = null;
            }
            if (generated == null || generated.def != race || generated.RaceProps == null
                || !generated.RaceProps.Humanlike || generated.RaceProps.body == null)
            {
                previewPawnFailed.Add(race);
                return null;
            }
            previewPawns[race] = generated;
            return generated;
        }

        private static float SegmentsWidth(string[] labels)
        {
            float widest = 0f;
            for (int i = 0; i < labels.Length; i++)
            {
                widest = Mathf.Max(widest, CoreWidgets.Width(labels[i], GameFont.Tiny) + 22f);
            }
            return Mathf.Ceil(widest * labels.Length);
        }

        // ----------------------------------------------------------- policy list

        private void DrawPoliciesPanel(Rect rect, SurgeryPolicyStorage storage)
        {
            Rect inner = CoreWidgets.Panel(rect, "PrisonerPanelRethemed.Surgery.Policies".Translate(),
                CoreWidgets.Icon("list"));
            if (inner.width <= 4f || inner.height <= 4f)
            {
                return;
            }

            float y = inner.y;
            float buttonHeight = 26f;
            float buttonGap = 4f;

            Rect newRect = new Rect(inner.x, y, inner.width, buttonHeight);
            if (CoreWidgets.Button(newRect, "PrisonerPanelRethemed.Surgery.NewPolicy".Translate(),
                    CoreWidgets.AddTex, Theme.HighlightGreen, true,
                    "PrisonerPanelRethemed.Surgery.NewPolicy.Tip".Translate()))
            {
                SurgeryPolicy created = storage.CreateSurgeryPolicy();
                if (created != null)
                {
                    SelectPolicy(created);
                }
            }
            y += buttonHeight + buttonGap;

            Rect templatesRect = new Rect(inner.x, y, inner.width, buttonHeight);
            if (CoreWidgets.Button(templatesRect, "PrisonerPanelRethemed.Surgery.Templates".Translate(),
                    CoreWidgets.FolderTex, Theme.HighlightBlue, true,
                    "PrisonerPanelRethemed.Surgery.Templates.Tip".Translate()))
            {
                OpenTemplatesForImport(storage);
            }
            y += buttonHeight + buttonGap;

            bool custom = selectedPolicy != null
                && !storage.IsNonePolicy(selectedPolicy)
                && !storage.IsClearPolicy(selectedPolicy);
            if (custom)
            {
                SurgeryPolicy currentDefault = storage.GetDefaultPolicy();
                bool isDefault = ReferenceEquals(currentDefault, selectedPolicy)
                    || (currentDefault != null && currentDefault.id == selectedPolicy.id);
                Rect defaultRect = new Rect(inner.x, y, inner.width, buttonHeight);
                if (CoreWidgets.Button(defaultRect, "PrisonerPanelRethemed.Surgery.SetDefault".Translate(),
                        CoreWidgets.StarTex, Theme.HighlightGreen, true,
                        "PrisonerPanelRethemed.Surgery.SetDefault.Tip".Translate(), on: isDefault))
                {
                    storage.SetDefaultSurgeryPolicy(selectedPolicy);
                }
                y += buttonHeight + buttonGap;
            }

            Rect listRect = new Rect(inner.x, y, inner.width, inner.yMax - y);
            if (listRect.height < 8f || listRect.width < 8f)
            {
                return;
            }
            List<SurgeryPolicy> policies = storage.GetAllSurgeryPolicy();
            if (policies == null || policies.Count == 0)
            {
                return;
            }

            float rowHeight = PolicyRowHeight;
            Rect view = Theme.BeginScroll(listRect, ref policyScroll, policies.Count * rowHeight);
            try
            {
                int first = Mathf.Max(0, Mathf.FloorToInt(policyScroll.y / rowHeight) - 1);
                int last = Mathf.Min(policies.Count - 1,
                    Mathf.CeilToInt((policyScroll.y + listRect.height) / rowHeight));
                for (int i = first; i <= last; i++)
                {
                    DrawPolicyRow(new Rect(view.x, i * rowHeight, view.width, rowHeight), policies[i], i, storage);
                }
            }
            finally
            {
                Theme.EndScroll();
            }
        }

        private void DrawPolicyRow(Rect row, SurgeryPolicy policy, int index, SurgeryPolicyStorage storage)
        {
            if (policy == null)
            {
                return;
            }
            bool selected = ReferenceEquals(policy, selectedPolicy);
            CoreWidgets.ListRow(row, selected, index % 2 == 1, Theme.HighlightBlue);

            string label;
            if (storage.IsNonePolicy(policy))
            {
                label = "None".Translate();
            }
            else if (storage.IsClearPolicy(policy))
            {
                label = "PrisonerPanelRethemed.Surgery.ClearPolicy".Translate();
            }
            else
            {
                label = policy.label ?? string.Empty;
            }

            float right = row.xMax - 6f;
            SurgeryPolicy defaultPolicy = storage.GetDefaultPolicy();
            bool isDefault = ReferenceEquals(defaultPolicy, policy)
                || (defaultPolicy != null && defaultPolicy.id == policy.id);
            if (isDefault)
            {
                right = CoreWidgets.MiniTag(right, row.center.y,
                    "PrisonerPanelRethemed.Surgery.DefaultTag".Translate(), Theme.HighlightGreen,
                    "PrisonerPanelRethemed.Surgery.DefaultTag.Tip".Translate());
            }

            int assigned = storage.GetPawnsAssignedTo(policy).Count;
            string countText = assigned.ToString();
            float countWidth = Mathf.Ceil(CoreWidgets.Width(countText, GameFont.Tiny)) + 2f;
            Rect countRect = new Rect(right - countWidth, row.y, countWidth, row.height);
            CoreWidgets.Line(countRect, countText, Theme.TextDim, GameFont.Tiny, TextAnchor.MiddleRight);
            CoreWidgets.Tip(countRect, "PrisonerPanelRethemed.Surgery.AssignedPawns".Translate(),
                "PrisonerPanelRethemed.Surgery.AssignedPawns.Tip".Translate(assigned));
            right = countRect.x - 4f;

            float nameWidth = Mathf.Max(0f, right - (row.x + 8f));
            if (nameWidth > 4f)
            {
                CoreWidgets.Line(new Rect(row.x + 8f, row.y, nameWidth, row.height), label, Theme.TextBright);
            }

            if (Widgets.ButtonInvisible(row) && !ReferenceEquals(policy, selectedPolicy))
            {
                SelectPolicy(policy);
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
        }

        private void OpenTemplatesForImport(SurgeryPolicyStorage storage)
        {
            Find.WindowStack.Add(new SurgeryTemplateWindow(null, delegate(SurgeryPolicy template)
            {
                SurgeryPolicy imported = storage.ImportPolicy(template);
                if (imported != null)
                {
                    SelectPolicy(imported);
                }
            }, false));
        }

        // --------------------------------------------------------- editor panel

        private void DrawEditorPanel(Rect rect, SurgeryPolicyStorage storage)
        {
            previewHoveredThisFrame = false;
            if (selectedPolicy == null)
            {
                selectedPolicy = storage.NonePolicy;
            }
            if (storage.IsNonePolicy(selectedPolicy) || storage.IsClearPolicy(selectedPolicy))
            {
                renameForPolicyId = int.MinValue;
                renameBuffer = string.Empty;
                DrawBaseInfo(rect, storage);
                return;
            }

            SurgeryPolicy policy = selectedPolicy;
            RecipeFilter filter = policy.RecipeFilter;
            if (filter == null)
            {
                filter = new RecipeFilter();
                policy.RecipeFilter = filter;
                policy.MarkDirty();
            }
            ThingDef race = filter.Race ?? RaceUtils.DefaultRace();
            if (filter.Race == null && race != null)
            {
                filter.Race = race;
            }
            if (renameForPolicyId != policy.id)
            {
                renameForPolicyId = policy.id;
                renameBuffer = policy.label ?? string.Empty;
            }

            float toolbarHeight = MeasureToolbar(rect, race);
            Rect toolbarRect = new Rect(rect.x, rect.y, rect.width, toolbarHeight);
            DrawToolbar(toolbarRect, policy, filter, race, storage);
            if (!ReferenceEquals(selectedPolicy, policy))
            {
                return;
            }

            Rect body = new Rect(rect.x, toolbarRect.yMax + PanelGap, rect.width,
                rect.yMax - toolbarRect.yMax - PanelGap);
            if (body.height < 40f || body.width <= 0f)
            {
                return;
            }

            bool stacked = body.width < 540f;
            if (!stacked)
            {
                Pawn previewPawn = body.width >= PreviewMinBodyWidth ? ResolvePreviewPawn(race) : null;
                float previewWidth = previewPawn != null
                    ? Mathf.Clamp(Mathf.Floor(body.width * 0.22f), PreviewMinWidth, PreviewMaxWidth)
                    : 0f;
                bool showPreview = previewPawn != null && previewWidth > 0f;
                float usable = body.width - PanelGap - (showPreview ? previewWidth + PanelGap : 0f);
                float leftWidth = Mathf.Floor(usable * 0.42f);
                float rightWidth = usable - leftWidth;
                if (leftWidth < 200f || rightWidth < 260f)
                {
                    stacked = true;
                }
                else
                {
                    Rect selectedRect = new Rect(body.x, body.y, leftWidth, body.height);
                    Rect operationsRect = new Rect(selectedRect.xMax + PanelGap, body.y, rightWidth, body.height);
                    DrawGuarded(SelectedPart, () => DrawSelectedPanel(selectedRect, policy, filter, race),
                        selectedRect);
                    DrawGuarded(OperationsPart,
                        () => DrawOperationsPanel(operationsRect, policy, filter, race), operationsRect);
                    if (showPreview)
                    {
                        Rect previewRect = new Rect(operationsRect.xMax + PanelGap, body.y,
                            previewWidth, body.height);
                        DrawPreviewPanel(previewRect, previewPawn);
                    }
                    return;
                }
            }

            float topHeight = Mathf.Floor((body.height - PanelGap) * 0.42f);
            float bottomHeight = body.height - PanelGap - topHeight;
            if (topHeight < 50f || bottomHeight < 50f)
            {
                DrawGuarded(OperationsPart, () => DrawOperationsPanel(body, policy, filter, race), body);
                return;
            }
            Rect topRect = new Rect(body.x, body.y, body.width, topHeight);
            Rect bottomRect = new Rect(body.x, topRect.yMax + PanelGap, body.width, bottomHeight);
            DrawGuarded(SelectedPart, () => DrawSelectedPanel(topRect, policy, filter, race), topRect);
            DrawGuarded(OperationsPart, () => DrawOperationsPanel(bottomRect, policy, filter, race),
                bottomRect);
        }

        private void DrawPreviewPanel(Rect rect, Pawn pawn)
        {
            Rect inner = CoreWidgets.Panel(rect, "PrisonerPanelRethemed.Surgery.Body".Translate(),
                CoreWidgets.Icon("user"));
            if (inner.width <= 8f || inner.height <= 8f)
            {
                return;
            }
            inner = inner.ContractedBy(2f);
            RecipeDef activeRecipe = previewHoveredThisFrame ? hoveredRecipe : previewRecipe;
            BodyPartRecord activePart = previewHoveredThisFrame ? hoveredPart : previewPart;
            NiceHealthTabCompat.DrawOperationPreview(inner, pawn, pawn, activeRecipe, activePart);
        }

        private void DrawBaseInfo(Rect rect, SurgeryPolicyStorage storage)
        {
            bool clear = storage.IsClearPolicy(selectedPolicy);
            string title = clear
                ? "PrisonerPanelRethemed.Surgery.ClearPolicy".Translate()
                : "None".Translate();
            string info = clear
                ? "PrisonerPanelRethemed.Surgery.ClearInfo".Translate()
                : "PrisonerPanelRethemed.Surgery.NoneInfo".Translate();
            Rect inner = CoreWidgets.Panel(rect, title, CoreWidgets.InfoTex);
            if (inner.width <= 4f || inner.height <= 4f)
            {
                return;
            }
            float y = inner.y;
            CoreWidgets.Wrapped(ref y, inner.x, inner.width, info, Theme.TextBright);
        }

        private ToolWidths ComputeToolWidths(Rect area, ThingDef race)
        {
            FillApplyModeLabels();
            string raceLabel = race != null ? race.LabelCap.ToString() : string.Empty;
            string saveLabel = "PrisonerPanelRethemed.Surgery.SaveTemplate".Translate();
            string loadLabel = "PrisonerPanelRethemed.Surgery.LoadTemplate".Translate();
            string deleteLabel = "PrisonerPanelRethemed.Surgery.DeletePolicy".Translate();
            return new ToolWidths
            {
                Name = Mathf.Clamp(Mathf.Floor(area.width * 0.22f), 120f, 220f),
                Race = Mathf.Clamp(CoreWidgets.ButtonWidth(raceLabel, true), 110f, 200f),
                Segments = SegmentsWidth(applyModeLabels),
                Save = CoreWidgets.ButtonWidth(saveLabel, true),
                Load = CoreWidgets.ButtonWidth(loadLabel, true),
                Delete = CoreWidgets.ButtonWidth(deleteLabel, true)
            };
        }

        private float MeasureToolbar(Rect area, ThingDef race)
        {
            ToolWidths widths = ComputeToolWidths(area, race);
            ToolFlow flow = new ToolFlow(area.x, area.y, area.width, ToolGap);
            flow.Next(widths.Name, ToolHeight);
            flow.Next(widths.Race, ToolHeight);
            flow.Next(widths.Segments, ToolHeight);
            flow.Next(widths.Save, ToolHeight);
            flow.Next(widths.Load, ToolHeight);
            flow.Next(widths.Delete, ToolHeight);
            return flow.Height;
        }

        private void DrawToolbar(Rect area, SurgeryPolicy policy, RecipeFilter filter, ThingDef race,
            SurgeryPolicyStorage storage)
        {
            ToolWidths widths = ComputeToolWidths(area, race);
            ToolFlow flow = new ToolFlow(area.x, area.y, area.width, ToolGap);

            Rect nameRect = flow.Next(widths.Name, ToolHeight);
            if (SearchField.TextBox(nameRect, ref renameBuffer, PolicyNameControl,
                    "PrisonerPanelRethemed.Surgery.NameHint".Translate(), 64))
            {
                if (!string.IsNullOrWhiteSpace(renameBuffer))
                {
                    policy.RenamableLabel = renameBuffer;
                    policy.MarkDirty();
                }
            }

            Rect raceRect = flow.Next(widths.Race, ToolHeight);
            string raceLabel = race != null ? race.LabelCap.ToString() : string.Empty;
            if (CoreWidgets.Button(raceRect, raceLabel, CoreWidgets.Icon("person"), Theme.HighlightBlue, true,
                    "PrisonerPanelRethemed.Surgery.ChooseRace.Tip".Translate()))
            {
                OpenRaceMenu(policy, filter, race);
            }

            Rect segmentsRect = flow.Next(widths.Segments, ToolHeight);
            FillApplyModeLabels();
            int pickedMode = CoreWidgets.Segments(segmentsRect, applyModeLabels, (int)filter.ApplyMode,
                Theme.HighlightGreen, "PrisonerPanelRethemed.Surgery.ApplyMode".Translate(),
                filter.ApplyMode.Tip());
            if (pickedMode >= 0 && pickedMode != (int)filter.ApplyMode)
            {
                filter.ApplyMode = (SurgeryApplyMode)pickedMode;
                policy.MarkDirty();
            }

            Rect saveRect = flow.Next(widths.Save, ToolHeight);
            if (CoreWidgets.Button(saveRect, "PrisonerPanelRethemed.Surgery.SaveTemplate".Translate(),
                    CoreWidgets.Icon("floppy-disk"), Theme.HighlightBlue, true,
                    "PrisonerPanelRethemed.Surgery.SaveTemplate.Tip".Translate()))
            {
                Find.WindowStack.Add(new SurgeryTemplateWindow(policy, null, true));
            }

            Rect loadRect = flow.Next(widths.Load, ToolHeight);
            if (CoreWidgets.Button(loadRect, "PrisonerPanelRethemed.Surgery.LoadTemplate".Translate(),
                    CoreWidgets.FolderTex, Theme.HighlightBlue, true,
                    "PrisonerPanelRethemed.Surgery.LoadTemplate.Tip".Translate()))
            {
                SurgeryPolicyStorage targetStorage = storage;
                Find.WindowStack.Add(new SurgeryTemplateWindow(null, delegate(SurgeryPolicy template)
                {
                    SurgeryPolicy imported = targetStorage.ImportPolicy(template);
                    if (imported != null)
                    {
                        SelectPolicy(imported);
                    }
                }, false));
            }

            Rect deleteRect = flow.Next(widths.Delete, ToolHeight);
            if (CoreWidgets.Button(deleteRect, "PrisonerPanelRethemed.Surgery.DeletePolicy".Translate(),
                    CoreWidgets.DeleteTex, Theme.HighlightRed, true,
                    "PrisonerPanelRethemed.Surgery.DeletePolicy.Tip".Translate()))
            {
                AcceptanceReport report = storage.TryDeleteSurgeryPolicy(policy);
                if (!report.Accepted)
                {
                    Messages.Message(report.Reason, MessageTypeDefOf.RejectInput, historical: false);
                }
                else
                {
                    SelectPolicy(storage.NonePolicy);
                }
            }
        }

        private void OpenRaceMenu(SurgeryPolicy policy, RecipeFilter filter, ThingDef currentRace)
        {
            List<ThemedMenuOption> options = new List<ThemedMenuOption>();
            foreach (ThingDef race in RaceUtils.GetAllRaces())
            {
                ThingDef local = race;
                if (local == null)
                {
                    continue;
                }
                options.Add(new ThemedMenuOption
                {
                    label = local.LabelCap.ToString(),
                    icon = CoreWidgets.Icon("person"),
                    iconColor = Theme.HighlightBlue,
                    selected = ReferenceEquals(local, currentRace),
                    action = delegate
                    {
                        int before = filter.AllowedItems != null ? filter.AllowedItems.Count : 0;
                        filter.Race = local;
                        filter.FilterItemsForRace(local);
                        int after = filter.AllowedItems != null ? filter.AllowedItems.Count : 0;
                        if (before > after)
                        {
                            Messages.Message("PrisonerPanelRethemed.Surgery.RacePruned".Translate(),
                                MessageTypeDefOf.CautionInput);
                        }
                        if (partFilter != null)
                        {
                            bool found = false;
                            foreach (BodyPartRecord part in BodyPartUtils.GetAllBodyPartsForRace(local))
                            {
                                if (part != null && part.def == partFilter)
                                {
                                    found = true;
                                    break;
                                }
                            }
                            if (!found)
                            {
                                partFilter = null;
                            }
                        }
                        policy.MarkDirty();
                    }
                });
            }
            Failsafe.Later(delegate
            {
                Find.WindowStack.Add(ThemedMenu.For(
                    "PrisonerPanelRethemed.Surgery.ChooseRace".Translate(), options));
            });
        }

        // ------------------------------------------------------- selected list

        private void DrawSelectedPanel(Rect rect, SurgeryPolicy policy, RecipeFilter filter, ThingDef race)
        {
            Rect inner = CoreWidgets.Panel(rect, "PrisonerPanelRethemed.Surgery.Selected".Translate(),
                CoreWidgets.Icon("list-checks"));
            if (inner.width <= 4f || inner.height <= 4f)
            {
                return;
            }
            List<RecipeFilterItem> items = filter.AllowedItems;
            if (items == null || items.Count == 0)
            {
                CoreWidgets.Empty(inner, "PrisonerPanelRethemed.Surgery.NoneSelected".Translate());
                return;
            }

            bool removedInvalid = false;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                RecipeFilterItem item = items[i];
                List<BodyPartRecord> parts;
                if (SurgeryOperationList.IsSelectedItemValid(item, race, out parts))
                {
                    continue;
                }
                if (item == null)
                {
                    items.RemoveAt(i);
                }
                else
                {
                    filter.RemoveItem(item);
                }
                removedInvalid = true;
            }
            if (removedInvalid)
            {
                policy.MarkDirty();
            }
            if (items.Count == 0)
            {
                CoreWidgets.Empty(inner, "PrisonerPanelRethemed.Surgery.NoneSelected".Translate());
                return;
            }

            float rowHeight = SelectedRowHeight;
            RecipeFilterItem toRemove = null;
            Rect view = Theme.BeginScroll(inner, ref selectedScroll, items.Count * rowHeight);
            try
            {
                int first = Mathf.Max(0, Mathf.FloorToInt(selectedScroll.y / rowHeight) - 1);
                int last = Mathf.Min(items.Count - 1,
                    Mathf.CeilToInt((selectedScroll.y + inner.height) / rowHeight));
                for (int i = first; i <= last; i++)
                {
                    DrawSelectedRow(new Rect(view.x, i * rowHeight, view.width, rowHeight), items[i],
                        race, i % 2 == 1, ref toRemove);
                }
            }
            finally
            {
                Theme.EndScroll();
            }
            if (toRemove != null)
            {
                filter.RemoveItem(toRemove);
                policy.MarkDirty();
            }
        }

        private void DrawSelectedRow(Rect row, RecipeFilterItem item, ThingDef race, bool odd,
            ref RecipeFilterItem toRemove)
        {
            if (item == null || item.Recipe == null)
            {
                return;
            }
            CoreWidgets.ListRow(row, false, odd, Theme.HighlightBlue);

            List<BodyPartRecord> parts = item.GetSelectedPartsWithRace(race);
            BodyPartRecord firstPart = parts != null && parts.Count > 0 ? parts[0] : null;
            if (Mouse.IsOver(row))
            {
                hoveredRecipe = item.Recipe;
                hoveredPart = firstPart;
                previewHoveredThisFrame = true;
            }
            Rect iconRect = new Rect(row.x + 4f, row.center.y - 12f, 24f, 24f);
            Texture icon = SurgeryIcons.RecipeIcon(item.Recipe, firstPart, out Color iconColor);
            CoreWidgets.IconSquare(iconRect, icon, Theme.HighlightBlue, iconColor, 1f);

            Rect deleteRect = new Rect(row.xMax - 28f, row.center.y - 12f, 24f, 24f);
            float textX = iconRect.xMax + 6f;
            float textWidth = Mathf.Max(0f, deleteRect.x - 4f - textX);
            if (textWidth > 4f)
            {
                CoreWidgets.Line(new Rect(textX, row.y + 4f, textWidth, 20f), item.Recipe.LabelCap,
                    Theme.TextBright);
                string sub = SurgeryOperationList.SelectedPartsLabel(parts);
                if (string.IsNullOrEmpty(sub) && item.Recipe.targetsBodyPart)
                {
                    string display = SurgeryRecipeIndex.DisplayLabel(item, race);
                    if (!string.IsNullOrEmpty(display) && display != item.Recipe.LabelCap)
                    {
                        sub = display;
                    }
                }
                if (!string.IsNullOrEmpty(sub))
                {
                    CoreWidgets.Line(new Rect(textX, row.y + 23f, textWidth, 16f), sub,
                        Theme.TextDim, GameFont.Tiny);
                }
            }

            if (CoreWidgets.IconButton(deleteRect, CoreWidgets.DeleteTex,
                    "PrisonerPanelRethemed.Surgery.Remove".Translate(),
                    "PrisonerPanelRethemed.Surgery.Remove.Tip".Translate(), false,
                    Theme.HighlightRed, true, 14f))
            {
                toRemove = item;
            }
            CoreWidgets.LazyTip(row, () => item.Recipe.LabelCap,
                () => item.Recipe.description ?? string.Empty);
        }

        // ----------------------------------------------------- operations list

        private void DrawOperationsPanel(Rect rect, SurgeryPolicy policy, RecipeFilter filter, ThingDef race)
        {
            float searchWidth = CoreWidgets.TitleSearchWidth(rect.width);
            Rect titleBar;
            Rect inner = CoreWidgets.Panel(rect, "PrisonerPanelRethemed.Surgery.Operations".Translate(),
                CoreWidgets.Icon("syringe"), out titleBar, searchWidth + 10f);
            if (inner.width <= 4f || inner.height <= 4f)
            {
                return;
            }

            Rect searchSlot = CoreWidgets.TitleSlot(titleBar, titleBar.xMax - 10f, searchWidth);
            if (SearchField.Draw(searchSlot, ref searchText, SurgerySearchControl,
                    "PrisonerPanelRethemed.Surgery.SearchHint".Translate(), null))
            {
                operationsScroll = Vector2.zero;
            }

            EnsureEntries(race);
            RefreshShown(race);

            Rect filterBar = new Rect(inner.x, inner.y, inner.width, FilterBarHeight);
            DrawFilterBar(filterBar, race);

            float noteHeight = inner.height > 70f ? NoteHeight : 0f;
            Rect noteRect = new Rect(inner.x, inner.yMax - noteHeight, inner.width, noteHeight);
            if (noteHeight > 0f)
            {
                CoreWidgets.Line(noteRect, "PrisonerPanelRethemed.Surgery.ApplyNote".Translate(),
                    Theme.TextFaint, GameFont.Tiny);
            }

            float listY = filterBar.yMax + 4f;
            Rect listRect = new Rect(inner.x, listY, inner.width,
                Mathf.Max(0f, noteRect.y - 2f - listY));
            if (listRect.height < 16f || listRect.width < 16f)
            {
                return;
            }
            if (shownEntries.Count == 0)
            {
                CoreWidgets.Empty(listRect, "PrisonerPanelRethemed.Surgery.NoOptions".Translate());
                return;
            }

            float rowHeight = OperationRowHeight;
            Rect view = Theme.BeginScroll(listRect, ref operationsScroll, shownEntries.Count * rowHeight);
            try
            {
                int first = Mathf.Max(0, Mathf.FloorToInt(operationsScroll.y / rowHeight) - 1);
                int last = Mathf.Min(shownEntries.Count - 1,
                    Mathf.CeilToInt((operationsScroll.y + listRect.height) / rowHeight));
                for (int i = first; i <= last; i++)
                {
                    DrawOperationRow(new Rect(view.x, i * rowHeight, view.width, rowHeight),
                        shownEntries[i], filter, race, policy, i);
                }
            }
            finally
            {
                Theme.EndScroll();
            }
        }

        private void DrawFilterBar(Rect bar, ThingDef race)
        {
            Rect modRect = new Rect(bar.x, bar.y, 24f, bar.height);
            Rect partRect = new Rect(modRect.xMax + 4f, bar.y, 24f, bar.height);

            string modTip = modFilter == null
                ? "PrisonerPanelRethemed.Surgery.Filter.ModTip".Translate()
                : (modFilter.Length == 0
                    ? "PrisonerPanelRethemed.Surgery.Filter.Vanilla".Translate()
                    : modFilter);
            if (CoreWidgets.IconButton(modRect, CoreWidgets.Icon("stack"),
                    "PrisonerPanelRethemed.Surgery.Filter.Mod".Translate(), modTip,
                    modFilter != null, Theme.HighlightBlue, true, 16f))
            {
                OpenModFilter();
            }

            string partTip = partFilter != null
                ? partFilter.LabelCap.ToString()
                : "PrisonerPanelRethemed.Surgery.Filter.PartTip".Translate();
            if (CoreWidgets.IconButton(partRect, CoreWidgets.Icon("person"),
                    "PrisonerPanelRethemed.Surgery.Filter.Part".Translate(), partTip,
                    partFilter != null, Theme.HighlightBlue, true, 16f))
            {
                OpenPartFilter(race);
            }
        }

        private void OpenModFilter()
        {
            List<string> mods = SurgeryOperationList.CollectModNames(entries);
            List<ThemedMenuOption> options = new List<ThemedMenuOption>(mods.Count + 1);
            options.Add(new ThemedMenuOption
            {
                label = "PrisonerPanelRethemed.Surgery.Filter.AllMods".Translate(),
                selected = modFilter == null,
                action = delegate { modFilter = null; }
            });
            for (int i = 0; i < mods.Count; i++)
            {
                string mod = mods[i];
                options.Add(new ThemedMenuOption
                {
                    label = mod.Length == 0
                        ? "PrisonerPanelRethemed.Surgery.Filter.Vanilla".Translate()
                        : mod,
                    selected = modFilter != null && string.Equals(modFilter, mod, StringComparison.Ordinal),
                    action = delegate { modFilter = mod; }
                });
            }
            Failsafe.Later(delegate
            {
                Find.WindowStack.Add(ThemedMenu.For(
                    "PrisonerPanelRethemed.Surgery.Filter.ModTitle".Translate(), options));
            });
        }

        private void OpenPartFilter(ThingDef race)
        {
            List<BodyPartDef> parts = SurgeryOperationList.CollectPartDefs(race);
            List<ThemedMenuOption> options = new List<ThemedMenuOption>(parts.Count + 1);
            options.Add(new ThemedMenuOption
            {
                label = "PrisonerPanelRethemed.Surgery.Filter.AllParts".Translate(),
                selected = partFilter == null,
                action = delegate { partFilter = null; }
            });
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPartDef def = parts[i];
                options.Add(new ThemedMenuOption
                {
                    label = def.LabelCap.ToString(),
                    selected = partFilter == def,
                    action = delegate { partFilter = def; }
                });
            }
            Failsafe.Later(delegate
            {
                Find.WindowStack.Add(ThemedMenu.For(
                    "PrisonerPanelRethemed.Surgery.Filter.PartTitle".Translate(), options));
            });
        }

        private void DrawOperationRow(Rect row, SurgeryOptionEntry entry, RecipeFilter filter, ThingDef race,
            SurgeryPolicy policy, int index)
        {
            if (entry == null || entry.Recipe == null)
            {
                return;
            }
            bool alreadySelected = SurgeryOperationList.IsAlreadySelected(filter, entry, race);
            float hover = CoreWidgets.ListRow(row, alreadySelected, index % 2 == 1, Theme.HighlightGreen);
            if (Mouse.IsOver(row))
            {
                hoveredRecipe = entry.Recipe;
                hoveredPart = entry.Part;
                previewHoveredThisFrame = true;
            }

            Rect iconRect = new Rect(row.x + 6f, row.center.y - 14f, 28f, 28f);
            Texture icon = SurgeryIcons.RecipeIcon(entry.Recipe, entry.Part, out Color iconColor);
            CoreWidgets.IconSquare(iconRect, icon,
                alreadySelected ? Theme.HighlightGreen : Theme.HighlightBlue, iconColor, 1f);

            Rect statusRect = new Rect(row.xMax - 6f - 24f, row.center.y - 12f, 24f, 24f);
            if (alreadySelected)
            {
                CoreWidgets.TickFace(statusRect, true, Theme.HighlightGreen, hover);
            }
            else
            {
                CoreWidgets.DrawIcon(Theme.Centered(statusRect.center, 16f),
                    CoreWidgets.Icon("plus"), Color.Lerp(Theme.TextDim, Theme.TextBright, hover));
            }

            float textX = iconRect.xMax + 8f;
            float textWidth = Mathf.Max(0f, statusRect.x - 6f - textX);
            if (textWidth > 4f)
            {
                CoreWidgets.Line(new Rect(textX, row.y + 4f, textWidth, 20f),
                    entry.Label ?? entry.Recipe.LabelCap.ToString(), Theme.TextBright);
                Rect bottomRect = new Rect(textX, row.y + 23f, textWidth, 17f);
                string partLabel = entry.PartLabel ?? string.Empty;
                string modName = entry.ModName ?? string.Empty;
                float modWidth = 0f;
                if (modName.Length > 0)
                {
                    modWidth = Mathf.Min(Mathf.Ceil(CoreWidgets.Width(modName, GameFont.Tiny)),
                        bottomRect.width * 0.45f);
                }
                if (partLabel.Length > 0)
                {
                    float partWidth = bottomRect.width - (modWidth > 0f ? modWidth + 6f : 0f);
                    if (partWidth > 4f)
                    {
                        CoreWidgets.Line(new Rect(bottomRect.x, bottomRect.y, partWidth, bottomRect.height),
                            partLabel, Theme.TextDim, GameFont.Tiny);
                    }
                }
                if (modWidth > 4f)
                {
                    CoreWidgets.Line(new Rect(bottomRect.xMax - modWidth, bottomRect.y, modWidth, bottomRect.height),
                        modName, Theme.TextFaint, GameFont.Tiny, TextAnchor.MiddleRight);
                }
            }

            CoreWidgets.LazyTip(row, () => entry.Label,
                () => entry.Recipe.description ?? string.Empty);

            if (Widgets.ButtonInvisible(row) && !alreadySelected)
            {
                RecipeFilterItem item = new RecipeFilterItem { Recipe = entry.Recipe };
                if (entry.Part != null)
                {
                    item.SetSelectedParts(new List<BodyPartRecord> { entry.Part });
                }
                filter.AddItem(item);
                policy.MarkDirty();
                previewRecipe = entry.Recipe;
                previewPart = entry.Part;
                SoundDefOf.Click.PlayOneShotOnCamera();
            }
        }
    }
}
