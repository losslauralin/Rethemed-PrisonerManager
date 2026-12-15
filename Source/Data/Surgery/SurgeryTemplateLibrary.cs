using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using RimWorld;
using Verse;

namespace PrisonerPanelRethemed.Surgery
{
    /// <summary>全局手术方案模板库（XML 文件，路径可在设置页里改）。</summary>
    public static class SurgeryTemplateLibrary
    {
        private const string DefaultFileName = "PrisonerPanelRethemed_SurgeryTemplates.xml";

        private static List<SurgeryPolicy> _templates;
        private static int _nextId = 1;
        private static bool _loaded;
        private static string _loadedPath;

        public static string DefaultFilePath => Path.Combine(GenFilePaths.ConfigFolderPath, DefaultFileName);

        public static string ResolvedFilePath => FilePath;

        private static string FilePath
        {
            get
            {
                string configured = PrisonerPanelRethemedMod.Settings?.templateFilePath;
                if (string.IsNullOrWhiteSpace(configured))
                {
                    return DefaultFilePath;
                }
                string path = configured.Trim();
                if (!Path.IsPathRooted(path))
                {
                    path = Path.Combine(GenFilePaths.ConfigFolderPath, path);
                }
                if (path.EndsWith("/") || path.EndsWith("\\") || Directory.Exists(path) || string.IsNullOrEmpty(Path.GetExtension(path)))
                {
                    return Path.Combine(path, DefaultFileName);
                }
                return path;
            }
        }

        public static IReadOnlyList<SurgeryPolicy> Templates
        {
            get
            {
                EnsureLoaded();
                return _templates;
            }
        }

        public static string GetPathProblem()
        {
            string filePath = FilePath;
            try
            {
                string directoryName = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
                {
                    Directory.CreateDirectory(directoryName);
                }
                if (Directory.Exists(filePath))
                {
                    return "PrisonerPanelRethemed.Settings.TemplatePath.Problem";
                }
                if (File.Exists(filePath))
                {
                    using (File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                    }
                }
                return null;
            }
            catch (Exception)
            {
                return "PrisonerPanelRethemed.Settings.TemplatePath.Problem";
            }
        }

        public static void EnsureLoaded()
        {
            string filePath = FilePath;
            if (_loaded && filePath == _loadedPath)
            {
                return;
            }
            _loaded = true;
            _loadedPath = filePath;
            _templates = new List<SurgeryPolicy>();
            _nextId = 1;
            try
            {
                if (!File.Exists(filePath))
                {
                    return;
                }
                XmlDocument document = new XmlDocument();
                document.Load(filePath);
                XmlElement root = document.DocumentElement;
                if (root == null)
                {
                    return;
                }
                _nextId = ParseInt(ChildText(root, "nextId"), 1);
                int dataVersion = ParseInt(ChildText(root, "dataVersion"), 1);
                if (dataVersion < 1)
                {
                    dataVersion = 1;
                }
                XmlElement templatesElement = root["templates"];
                if (templatesElement != null)
                {
                    foreach (XmlNode node in templatesElement.ChildNodes)
                    {
                        if (node.NodeType != XmlNodeType.Element)
                        {
                            continue;
                        }
                        SurgeryPolicy policy = ReadPolicy(node);
                        if (policy != null)
                        {
                            _templates.Add(policy);
                        }
                    }
                }
                if (_templates.Count > 0)
                {
                    int maxId = _templates.Max(template => template.id);
                    if (_nextId <= maxId)
                    {
                        _nextId = maxId + 1;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error(PrisonerPanelRethemedMod.LogTag + " 读取全局手术方案模板失败: " + e);
                Notify("PrisonerPanelRethemed.Surgery.Templates.LoadFailed");
                _templates = new List<SurgeryPolicy>();
                _nextId = 1;
            }
        }

        public static SurgeryPolicy AddFrom(SurgeryPolicy source, string name)
        {
            EnsureLoaded();
            SurgeryPolicy template = source.Clone();
            template.id = _nextId++;
            template.label = string.IsNullOrWhiteSpace(name) ? source.label : name;
            _templates.Add(template);
            Save();
            return template;
        }

        public static void Overwrite(SurgeryPolicy template, SurgeryPolicy source)
        {
            EnsureLoaded();
            if (template != null && source != null)
            {
                template.RecipeFilter = source.Clone().RecipeFilter;
                Save();
            }
        }

        public static void Remove(SurgeryPolicy template)
        {
            EnsureLoaded();
            if (template != null && _templates.Remove(template))
            {
                Save();
            }
        }

        public static void Save()
        {
            try
            {
                if (_templates == null)
                {
                    EnsureLoaded();
                }
                XmlDocument document = new XmlDocument();
                document.AppendChild(document.CreateXmlDeclaration("1.0", "utf-8", null));
                XmlElement root = document.CreateElement("SurgeryTemplates");
                document.AppendChild(root);
                AppendText(document, root, "dataVersion", 1.ToString(CultureInfo.InvariantCulture));
                AppendText(document, root, "nextId", _nextId.ToString(CultureInfo.InvariantCulture));
                XmlElement templatesElement = document.CreateElement("templates");
                root.AppendChild(templatesElement);
                foreach (SurgeryPolicy template in _templates)
                {
                    if (template == null)
                    {
                        continue;
                    }
                    XmlElement policyElement = document.CreateElement("li");
                    templatesElement.AppendChild(policyElement);
                    AppendText(document, policyElement, "id", template.id.ToString(CultureInfo.InvariantCulture));
                    AppendText(document, policyElement, "label", template.label ?? string.Empty);
                    RecipeFilter filter = template.RecipeFilter;
                    if (filter == null)
                    {
                        continue;
                    }
                    AppendText(document, policyElement, "applyMode", filter.ApplyMode.ToString());
                    AppendText(document, policyElement, "raceDefName", filter.Race?.defName ?? filter.raceDefName ?? string.Empty);
                    XmlElement itemsElement = document.CreateElement("items");
                    policyElement.AppendChild(itemsElement);
                    if (filter.AllowedItems == null)
                    {
                        continue;
                    }
                    foreach (RecipeFilterItem item in filter.AllowedItems)
                    {
                        if (item == null)
                        {
                            continue;
                        }
                        XmlElement itemElement = document.CreateElement("li");
                        itemsElement.AppendChild(itemElement);
                        AppendText(document, itemElement, "recipeDefName", item.Recipe?.defName ?? item.recipeDefName ?? string.Empty);
                        List<string> partNames = item.SelectedPartDefNames
                            ?? item.SelectedPartDefs?.Select(def => def?.defName).ToList();
                        AppendStringList(document, itemElement, "partDefNames", partNames);
                        AppendStringList(document, itemElement, "partLabels", item.SelectedPartLabels);
                    }
                }
                string filePath = FilePath;
                string directoryName = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directoryName))
                {
                    Directory.CreateDirectory(directoryName);
                }
                document.Save(filePath);
            }
            catch (Exception e)
            {
                Log.Error(PrisonerPanelRethemedMod.LogTag + " 保存全局手术方案模板失败: " + e);
                Notify("PrisonerPanelRethemed.Surgery.Templates.SaveFailed");
            }
        }

        private static void Notify(string messageKey)
        {
            if (Current.ProgramState == ProgramState.Playing)
            {
                Messages.Message(messageKey.Translate(), MessageTypeDefOf.RejectInput, historical: false);
            }
        }

        private static SurgeryPolicy ReadPolicy(XmlNode node)
        {
            try
            {
                XmlElement element = node as XmlElement;
                XmlElement filterElement = element?["recipeFilter"];
                int id = ParseInt(ChildText(node, "id"), 0);
                string label = ChildText(node, "label") ?? string.Empty;
                SurgeryPolicy policy = new SurgeryPolicy(id, label);
                RecipeFilter filter = new RecipeFilter();

                string applyModeText = ChildText(node, "applyMode") ?? ChildText(filterElement, "ApplyMode");
                filter.ApplyMode = ParseEnum(applyModeText, SurgeryApplyMode.ReplaceAll);
                filter.raceDefName = ChildText(node, "raceDefName") ?? ChildText(filterElement, "Race");
                filter.Race = string.IsNullOrEmpty(filter.raceDefName)
                    ? RaceUtils.DefaultRace()
                    : DefDatabase<ThingDef>.GetNamedSilentFail(filter.raceDefName);

                XmlElement itemsElement = element?["items"] ?? filterElement?["AllowedItems"];
                if (itemsElement != null)
                {
                    foreach (XmlNode itemNode in itemsElement.ChildNodes)
                    {
                        if (itemNode.NodeType != XmlNodeType.Element)
                        {
                            continue;
                        }
                        RecipeFilterItem item = new RecipeFilterItem();
                        item.recipeDefName = ChildText(itemNode, "recipeDefName") ?? ChildText(itemNode, "Recipe");
                        item.Recipe = string.IsNullOrEmpty(item.recipeDefName)
                            ? null
                            : DefDatabase<RecipeDef>.GetNamedSilentFail(item.recipeDefName);
                        List<string> partNames = ReadStringList(itemNode, "partDefNames")
                            ?? ReadStringList(itemNode, "SelectedPartDefs");
                        List<string> labels = ReadStringList(itemNode, "partLabels")
                            ?? ReadStringList(itemNode, "SelectedPartLabels");
                        List<BodyPartDef> defs = partNames?.Select(name => string.IsNullOrEmpty(name)
                            ? null
                            : DefDatabase<BodyPartDef>.GetNamedSilentFail(name)).ToList();
                        item.SetSelectedPartData(defs, partNames, labels);
                        filter.AddItemDirect(item);
                    }
                }
                policy.RecipeFilter = filter;
                return policy;
            }
            catch (Exception e)
            {
                Log.Error(PrisonerPanelRethemedMod.LogTag + " 读取单个手术方案模板失败: " + e);
                return null;
            }
        }

        private static string ChildText(XmlNode node, string name)
        {
            return (node as XmlElement)?[name]?.InnerText;
        }

        private static int ParseInt(string text, int fallback)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)
                ? result
                : fallback;
        }

        private static T ParseEnum<T>(string text, T fallback) where T : struct
        {
            return !string.IsNullOrEmpty(text) && Enum.TryParse(text, out T result) ? result : fallback;
        }

        private static List<string> ReadStringList(XmlNode node, string name)
        {
            XmlElement element = (node as XmlElement)?[name];
            if (element == null)
            {
                return null;
            }
            List<string> list = new List<string>();
            foreach (XmlNode child in element.ChildNodes)
            {
                if (child.NodeType == XmlNodeType.Element)
                {
                    list.Add(child.InnerText);
                }
            }
            return list;
        }

        private static void AppendText(XmlDocument document, XmlElement parent, string name, string text)
        {
            XmlElement element = document.CreateElement(name);
            element.InnerText = text ?? string.Empty;
            parent.AppendChild(element);
        }

        private static void AppendStringList(XmlDocument document, XmlElement parent, string name, List<string> values)
        {
            XmlElement element = document.CreateElement(name);
            parent.AppendChild(element);
            if (values == null)
            {
                return;
            }
            foreach (string value in values)
            {
                XmlElement item = document.CreateElement("li");
                item.InnerText = value ?? string.Empty;
                element.AppendChild(item);
            }
        }
    }
}
