using System;
using System.Collections.Generic;
using PrisonerPanelRethemed.Surgery;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed.UI
{
    /// <summary>
    /// Surgery template library: load a template onto a new policy or overwrite/save
    /// templates from the current policy. Built on UI Rethemed - Core.
    /// </summary>
    public class SurgeryTemplateWindow : ThemedPopup
    {
        private const string TemplatesPart = "PrisonerPanelRethemed.Surgery.Part.Templates";
        private const string TemplateSearchControl = "PrisonerPanelRethemed_TemplateSearch";
        private const string TemplateNameControl = "PrisonerPanelRethemed_TemplateName";

        private const float RowHeight = 40f;
        private const float SaveRowHeight = 28f;
        private const float SaveRowGap = 8f;

        private readonly SurgeryPolicy currentPolicy;
        private readonly Action<SurgeryPolicy> onLoad;
        private readonly bool saveMode;

        private string searchText = string.Empty;
        private string saveName = string.Empty;
        private Vector2 scroll;
        private readonly List<SurgeryPolicy> shown = new List<SurgeryPolicy>();

        public SurgeryTemplateWindow(SurgeryPolicy currentPolicy, Action<SurgeryPolicy> onLoad, bool saveMode)
        {
            this.currentPolicy = currentPolicy;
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
            Rect body = TitleBar(inRect, CoreWidgets.Icon("folder-open"),
                "PrisonerPanelRethemed.Surgery.Templates.Title".Translate(), null, null);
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
                    "PrisonerPanelRethemed.Surgery.Templates.SearchHint".Translate(), null))
            {
                scroll = Vector2.zero;
            }

            float bottomRoom = saveMode ? SaveRowHeight + SaveRowGap : 0f;
            float listTop = searchRect.yMax + 6f;
            float listBottom = body.yMax - bottomRoom;
            Rect listRect = new Rect(body.x, listTop, body.width, Mathf.Max(0f, listBottom - listTop));

            IReadOnlyList<SurgeryPolicy> templates = SurgeryTemplateLibrary.Templates;
            shown.Clear();
            string filter = (searchText ?? string.Empty).Trim();
            for (int i = 0; i < templates.Count; i++)
            {
                SurgeryPolicy template = templates[i];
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
                        "PrisonerPanelRethemed.Surgery.Templates.Empty".Translate());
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

        private void DrawTemplateRow(Rect row, SurgeryPolicy template, bool odd)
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
                ? "PrisonerPanelRethemed.Surgery.Templates.Overwrite".Translate()
                : "PrisonerPanelRethemed.Surgery.Templates.Load".Translate();
            float actionWidth = Mathf.Min(CoreWidgets.ButtonWidth(actionLabel, false),
                Mathf.Max(60f, row.width * 0.36f));
            Rect actionRect = new Rect(right - actionWidth, row.y + 7f, actionWidth, 26f);
            right = actionRect.x - 6f;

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
                    SurgeryTemplateLibrary.Overwrite(template, currentPolicy);
                    Messages.Message("PrisonerPanelRethemed.Surgery.Templates.Saved".Translate(),
                        MessageTypeDefOf.PositiveEvent);
                }
                else
                {
                    Action<SurgeryPolicy> callback = onLoad;
                    callback?.Invoke(template);
                    Close();
                }
            }

            if (CoreWidgets.IconButton(deleteRect, CoreWidgets.DeleteTex,
                    "PrisonerPanelRethemed.Surgery.Templates.Delete".Translate(),
                    "PrisonerPanelRethemed.Surgery.Templates.Delete.Tip".Translate(), false,
                    Theme.HighlightRed, true, 14f))
            {
                SurgeryPolicy target = template;
                CoreWidgets.Confirm(
                    "PrisonerPanelRethemed.Surgery.Templates.DeleteConfirm".Translate(target.label ?? string.Empty),
                    delegate { SurgeryTemplateLibrary.Remove(target); });
            }
        }

        private void DrawSaveRow(Rect row)
        {
            string saveLabel = "PrisonerPanelRethemed.Surgery.Templates.Save".Translate();
            float saveWidth = CoreWidgets.ButtonWidth(saveLabel, true);
            Rect saveRect = new Rect(row.xMax - saveWidth, row.y, saveWidth, row.height);
            Rect nameRect = new Rect(row.x, row.y, Mathf.Max(0f, row.width - saveWidth - 6f), row.height);
            SearchField.TextBox(nameRect, ref saveName, TemplateNameControl,
                "PrisonerPanelRethemed.Surgery.Templates.NameHint".Translate(), 64);
            if (CoreWidgets.Button(saveRect, saveLabel, CoreWidgets.CheckTex, Theme.HighlightGreen, true))
            {
                if (string.IsNullOrWhiteSpace(saveName))
                {
                    Messages.Message("PrisonerPanelRethemed.Surgery.Templates.NeedName".Translate(),
                        MessageTypeDefOf.RejectInput);
                    return;
                }
                if (currentPolicy == null)
                {
                    return;
                }
                SurgeryTemplateLibrary.AddFrom(currentPolicy, saveName);
                Messages.Message("PrisonerPanelRethemed.Surgery.Templates.Saved".Translate(),
                    MessageTypeDefOf.PositiveEvent);
                saveName = string.Empty;
            }
        }
    }
}
