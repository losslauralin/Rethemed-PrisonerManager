using System;
using System.Collections.Generic;
using PrisonerPanelRethemed.Genes;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed.UI
{
    /// <summary>
    /// Gene extraction template library: load a template onto a new extraction request or
    /// overwrite/save templates from the current gene selection. Built on UI Rethemed - Core.
    /// </summary>
    public class GeneTemplateWindow : ThemedPopup
    {
        private const string TemplatesPart = "PrisonerPanelRethemed.Gene.Templates.Part";
        private const string TemplateSearchControl = "PrisonerPanelRethemed_GeneTemplateSearch";
        private const string TemplateNameControl = "PrisonerPanelRethemed_GeneTemplateName";

        private const float RowHeight = 40f;
        private const float SaveRowHeight = 28f;
        private const float SaveRowGap = 8f;

        private readonly List<GeneDef> currentGenes;
        private readonly bool currentSkipStored;
        private readonly Action<GeneExtractionTemplate> onLoad;
        private readonly bool saveMode;

        private string searchText = string.Empty;
        private string saveName = string.Empty;
        private Vector2 scroll;
        private readonly List<GeneExtractionTemplate> shown = new List<GeneExtractionTemplate>();

        public GeneTemplateWindow(List<GeneDef> currentGenes, bool currentSkipStored,
            Action<GeneExtractionTemplate> onLoad, bool saveMode)
        {
            this.currentGenes = currentGenes;
            this.currentSkipStored = currentSkipStored;
            this.onLoad = onLoad;
            this.saveMode = saveMode;

            OpensWith(RevealLook.Rise);
            resizeable = true;
            onlyOneOfTypeAllowed = true;
            closeOnCancel = true;
            closeOnAccept = false;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;

            Failsafe.Label(TemplatesPart, TemplatesPart);
        }

        public override Vector2 InitialSize => new Vector2(600f, 640f);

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
            Rect body = TitleBar(inRect, CoreWidgets.Icon("dna"),
                "PrisonerPanelRethemed.Gene.Templates.Title".Translate(), null, null);
            if (body.width <= 0f || body.height <= 0f)
            {
                return;
            }
            if (Failsafe.Failed(TemplatesPart))
            {
                CoreWidgets.Empty(body, "PrisonerPanelRethemed.PartFailed".Translate());
                return;
            }
            string problem = Failsafe.Isolated(() => DrawTemplates(body));
            if (problem != null)
            {
                Failsafe.Fail(TemplatesPart, problem);
            }
        }

        private void DrawTemplates(Rect body)
        {
            Rect searchRect = new Rect(body.x, body.y, body.width, SearchField.Height);
            if (SearchField.Draw(searchRect, ref searchText, TemplateSearchControl,
                    "PrisonerPanelRethemed.Gene.Templates.SearchHint".Translate(), null))
            {
                scroll = Vector2.zero;
            }

            float bottomRoom = saveMode ? SaveRowHeight + SaveRowGap : 0f;
            float listTop = searchRect.yMax + 6f;
            float listBottom = body.yMax - bottomRoom;
            Rect listRect = new Rect(body.x, listTop, body.width, Mathf.Max(0f, listBottom - listTop));

            IReadOnlyList<GeneExtractionTemplate> templates = GeneTemplateLibrary.Templates;
            shown.Clear();
            string filter = (searchText ?? string.Empty).Trim();
            for (int i = 0; i < templates.Count; i++)
            {
                GeneExtractionTemplate template = templates[i];
                if (template == null)
                {
                    continue;
                }
                if (filter.Length > 0
                    && (template.label ?? string.Empty).IndexOf(filter, StringComparison.InvariantCultureIgnoreCase) < 0)
                {
                    continue;
                }
                shown.Add(template);
            }

            if (listRect.height > 4f && listRect.width > 4f)
            {
                if (shown.Count == 0)
                {
                    CoreWidgets.Empty(listRect,
                        "PrisonerPanelRethemed.Gene.Templates.Empty".Translate());
                }
                else
                {
                    float rowHeight = RowHeight;
                    Rect view = Theme.BeginScroll(listRect, ref scroll, shown.Count * rowHeight);
                    try
                    {
                        int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / rowHeight) - 1);
                        int last = Mathf.Min(shown.Count - 1,
                            Mathf.CeilToInt((scroll.y + listRect.height) / rowHeight));
                        for (int i = first; i <= last; i++)
                        {
                            DrawTemplateRow(new Rect(view.x, i * rowHeight, view.width, rowHeight),
                                shown[i], i % 2 == 1);
                        }
                    }
                    finally
                    {
                        Theme.EndScroll();
                    }
                }
            }

            if (saveMode)
            {
                DrawSaveRow(new Rect(body.x, body.yMax - SaveRowHeight, body.width, SaveRowHeight));
            }
        }

        private void DrawTemplateRow(Rect row, GeneExtractionTemplate template, bool odd)
        {
            if (template == null)
            {
                return;
            }
            CoreWidgets.ListRow(row, false, odd, Theme.HighlightBlue);

            float right = row.xMax - 4f;
            Rect deleteRect = new Rect(right - 24f, row.center.y - 12f, 24f, 24f);
            right = deleteRect.x - 6f;

            string actionLabel = saveMode
                ? "PrisonerPanelRethemed.Gene.Templates.Overwrite".Translate()
                : "PrisonerPanelRethemed.Gene.Templates.Load".Translate();
            float actionWidth = Mathf.Min(CoreWidgets.ButtonWidth(actionLabel, false),
                Mathf.Max(60f, row.width * 0.36f));
            Rect actionRect = new Rect(right - actionWidth, row.y + 7f, actionWidth, 26f);
            right = actionRect.x - 6f;

            int geneCount = template.geneDefNames == null ? 0 : template.geneDefNames.Count;
            string countLabel = "PrisonerPanelRethemed.Gene.Templates.GeneCount".Translate(geneCount);
            float countWidth = Mathf.Min(CoreWidgets.Width(countLabel, GameFont.Tiny) + 2f,
                Mathf.Max(0f, right - row.x - 24f));
            Rect countRect = new Rect(right - countWidth, row.y, countWidth, row.height);
            if (countRect.width > 4f)
            {
                CoreWidgets.Line(countRect, countLabel, Theme.TextDim, GameFont.Tiny, TextAnchor.MiddleRight);
            }
            right = countRect.x - 6f;

            Rect nameRect = new Rect(row.x + 8f, row.y, Mathf.Max(0f, right - row.x - 8f), row.height);
            if (nameRect.width > 4f)
            {
                CoreWidgets.Line(nameRect, template.label ?? string.Empty, Theme.TextBright);
            }

            Color actionAccent = saveMode ? Theme.HighlightYellow : Theme.HighlightBlue;
            if (CoreWidgets.Button(actionRect, actionLabel, null, actionAccent))
            {
                if (saveMode)
                {
                    GeneTemplateLibrary.Overwrite(template, currentGenes, currentSkipStored);
                    Messages.Message("PrisonerPanelRethemed.Gene.Templates.Saved".Translate(),
                        MessageTypeDefOf.PositiveEvent);
                }
                else
                {
                    Action<GeneExtractionTemplate> callback = onLoad;
                    callback?.Invoke(template);
                    Close();
                }
            }

            if (CoreWidgets.IconButton(deleteRect, CoreWidgets.DeleteTex,
                    "PrisonerPanelRethemed.Gene.Templates.Delete".Translate(),
                    "PrisonerPanelRethemed.Gene.Templates.Delete.Tip".Translate(), false,
                    Theme.HighlightRed, true, 14f))
            {
                GeneExtractionTemplate target = template;
                CoreWidgets.Confirm(
                    "PrisonerPanelRethemed.Gene.Templates.DeleteConfirm".Translate(target.label ?? string.Empty),
                    delegate { GeneTemplateLibrary.Remove(target); });
            }
        }

        private void DrawSaveRow(Rect row)
        {
            string saveLabel = "PrisonerPanelRethemed.Gene.Templates.Save".Translate();
            float saveWidth = CoreWidgets.ButtonWidth(saveLabel, true);
            Rect saveRect = new Rect(row.xMax - saveWidth, row.y, saveWidth, row.height);
            Rect nameRect = new Rect(row.x, row.y, Mathf.Max(0f, row.width - saveWidth - 6f), row.height);
            SearchField.TextBox(nameRect, ref saveName, TemplateNameControl,
                "PrisonerPanelRethemed.Gene.Templates.NameHint".Translate(), 64);
            if (CoreWidgets.Button(saveRect, saveLabel, CoreWidgets.CheckTex, Theme.HighlightGreen, true))
            {
                if (string.IsNullOrWhiteSpace(saveName))
                {
                    Messages.Message("PrisonerPanelRethemed.Gene.Templates.NeedName".Translate(),
                        MessageTypeDefOf.RejectInput);
                    return;
                }
                GeneTemplateLibrary.AddFrom(saveName.Trim(), currentGenes, currentSkipStored);
                Messages.Message("PrisonerPanelRethemed.Gene.Templates.Saved".Translate(),
                    MessageTypeDefOf.PositiveEvent);
                saveName = string.Empty;
            }
        }
    }
}
