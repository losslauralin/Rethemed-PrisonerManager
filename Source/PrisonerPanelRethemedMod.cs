using System;
using HarmonyLib;
using PrisonerPanelRethemed.Surgery;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed
{
    /// <summary>模组入口：设置对象、Core 主题化的设置页、Harmony 补丁与启动日志。</summary>
    public class PrisonerPanelRethemedMod : Mod
    {
        public const string LogTag = "[PrisonerPanelRethemed]";
        public const string HarmonyId = "loss.prisonerpanelrethemed";

        public static PrisonerPanelRethemedMod Instance;
        public static PrisonerPanelRethemedSettings Settings;

        private static SettingsCards cards;
        private readonly Action<Listing_Standard> defaultsBody;
        private readonly Action<Listing_Standard> templatesBody;
        private readonly Func<float, float, float> pageBody;

        private Vector2 scroll;
        private float contentHeight = 460f;

        public PrisonerPanelRethemedMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<PrisonerPanelRethemedSettings>();

            cards = new SettingsCards("PrisonerPanelRethemed", () => Settings.openSettings);
            defaultsBody = DrawDefaultsCard;
            templatesBody = DrawTemplatesCard;
            pageBody = DrawPage;

            SettingsWindow.UseTheme(this);
            SettingsWindow.Size(this, 760f, 560f);

            new Harmony(HarmonyId).PatchAll(typeof(PrisonerPanelRethemedMod).Assembly);

            StartupLog.WhenLoaded("UI Rethemed - Prisoner Panel", content.ModMetaData.ModVersion, true,
                typeof(PrisonerPanelRethemedMod).Assembly);
            Log.Message(LogTag + " loaded.");
        }

        public override string SettingsCategory()
        {
            return "PrisonerPanelRethemed.ModName".Translate();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            if (Settings == null || cards == null)
            {
                return;
            }
            float drawn = cards.Column(inRect, ref scroll, Mathf.Max(contentHeight, inRect.height), pageBody);
            contentHeight = Mathf.Max(drawn, inRect.height);
            cards.Finish();
        }

        private float DrawPage(float y, float width)
        {
            y = cards.Card(y, width, "defaults", CoreWidgets.FilterTex,
                "PrisonerPanelRethemed.Settings.Defaults".Translate(), SummaryOfDefaults(), defaultsBody);
            y += SettingsCards.CardGap;

            y = cards.Card(y, width, "templates", CoreWidgets.FolderTex,
                "PrisonerPanelRethemed.Settings.Templates".Translate(), SummaryOfTemplates(), templatesBody);
            y += SettingsCards.CardGap;

            // 指向 Core 设置里本模组自己的配色/纹样页。
            return cards.ThemeLink(y, width);
        }

        private void DrawDefaultsCard(Listing_Standard listing)
        {
            SettingsCards.Tick(listing, "PrisonerPanelRethemed.Settings.DefaultBloodfeed".Translate(),
                ref Settings.defaultBloodfeed, "PrisonerPanelRethemed.Settings.DefaultBloodfeed.Tip".Translate());

            SettingsCards.Tick(listing, "PrisonerPanelRethemed.Settings.DefaultHemogenFarm".Translate(),
                ref Settings.defaultHemogenFarm, "PrisonerPanelRethemed.Settings.DefaultHemogenFarm.Tip".Translate());

            SettingsCards.Hint(listing, "PrisonerPanelRethemed.Settings.Defaults.Hint".Translate());
        }

        private void DrawTemplatesCard(Listing_Standard listing)
        {
            Rect line = listing.GetRect(SettingsCards.LineHeight);
            CoreWidgets.Line(SettingsCards.NameOf(line), "PrisonerPanelRethemed.Settings.TemplatePath".Translate(), Theme.TextBright);
            SearchField.TextBox(SettingsCards.ControlOf(line),
                ref Settings.templateFilePath,
                "PrisonerPanelRethemed_TemplatePath",
                "PrisonerPanelRethemed.Settings.TemplatePath.Hint".Translate(),
                256);
            listing.Gap(4f);

            SettingsCards.Hint(listing,
                "PrisonerPanelRethemed.Settings.TemplatePath.Resolved".Translate(SurgeryTemplateLibrary.ResolvedFilePath));
            SettingsCards.Hint(listing,
                "PrisonerPanelRethemed.Settings.TemplatePath.DefaultHint".Translate(SurgeryTemplateLibrary.DefaultFilePath));

            if (SurgeryTemplateLibrary.GetPathProblem() != null)
            {
                SettingsCards.Warning(listing, "PrisonerPanelRethemed.Settings.TemplatePath.Problem".Translate());
            }

            bool changed = !string.IsNullOrWhiteSpace(Settings.templateFilePath);
            if (SettingsCards.ResetButton(listing,
                    "PrisonerPanelRethemed.Settings.TemplatePath.Reset".Translate(),
                    changed,
                    "PrisonerPanelRethemed.Settings.TemplatePath.Reset.Tip".Translate(),
                    "PrisonerPanelRethemed.Settings.TemplatePath.Reset.Nothing".Translate()))
            {
                Settings.templateFilePath = string.Empty;
            }
        }

        private static string SummaryOfDefaults()
        {
            string on = "PrisonerPanelRethemed.Settings.DefaultsSummary.On".Translate();
            string off = "PrisonerPanelRethemed.Settings.DefaultsSummary.Off".Translate();
            string bloodfeed = Settings.defaultBloodfeed ? on : off;
            string hemogen = Settings.defaultHemogenFarm ? on : off;
            return "PrisonerPanelRethemed.Settings.DefaultBloodfeed".Translate() + ": " + bloodfeed
                + "   " + "PrisonerPanelRethemed.Settings.DefaultHemogenFarm".Translate() + ": " + hemogen;
        }

        private static string SummaryOfTemplates()
        {
            if (Settings == null || string.IsNullOrWhiteSpace(Settings.templateFilePath))
            {
                return "PrisonerPanelRethemed.Settings.Templates.Default".Translate();
            }
            return SurgeryTemplateLibrary.ResolvedFilePath;
        }

        public override void WriteSettings()
        {
            if (Settings != null
                && !string.IsNullOrWhiteSpace(Settings.templateFilePath)
                && SurgeryTemplateLibrary.GetPathProblem() != null)
            {
                Settings.templateFilePath = string.Empty;
            }
            base.WriteSettings();
        }
    }
}
