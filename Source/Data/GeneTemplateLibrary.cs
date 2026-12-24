using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using PrisonerPanelRethemed.Surgery;
using RimWorld;
using Verse;

namespace PrisonerPanelRethemed.Genes
{
    /// <summary>可跨存档保存的基因提取方案。</summary>
    public class GeneExtractionTemplate
    {
        public int id;
        public string label;
        public List<string> geneDefNames = new List<string>();
        public bool skipStoredInBank;

        public GeneExtractionTemplate Clone()
        {
            return new GeneExtractionTemplate
            {
                id = id,
                label = label,
                geneDefNames = geneDefNames == null ? new List<string>() : new List<string>(geneDefNames),
                skipStoredInBank = skipStoredInBank
            };
        }

        public List<GeneDef> ResolveGenes(out int missingCount)
        {
            List<GeneDef> result = new List<GeneDef>();
            missingCount = 0;
            HashSet<GeneDef> seen = new HashSet<GeneDef>();
            if (geneDefNames == null)
            {
                return result;
            }
            foreach (string name in geneDefNames)
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    missingCount++;
                    continue;
                }
                GeneDef gene = DefDatabase<GeneDef>.GetNamedSilentFail(name);
                if (gene == null)
                {
                    missingCount++;
                    continue;
                }
                if (!gene.passOnDirectly || gene.biostatArc != 0)
                {
                    continue;
                }
                if (seen.Add(gene))
                {
                    result.Add(gene);
                }
            }
            return result;
        }
    }

    /// <summary>全局基因提取方案模板库（XML 文件，与手术模板库同目录）。</summary>
    public static class GeneTemplateLibrary
    {
        public const string DefaultFileName = "PrisonerPanelRethemed_GeneTemplates.xml";

        private static List<GeneExtractionTemplate> _templates;
        private static int _nextId = 1;
        private static bool _loaded;
        private static string _loadedPath;

        public static string DefaultFilePath => Path.Combine(GenFilePaths.ConfigFolderPath, DefaultFileName);

        public static string ResolvedFilePath => FilePath;

        private static string FilePath
        {
            get
            {
                string directory = Path.GetDirectoryName(SurgeryTemplateLibrary.ResolvedFilePath);
                if (string.IsNullOrEmpty(directory))
                {
                    directory = GenFilePaths.ConfigFolderPath;
                }
                return Path.Combine(directory, DefaultFileName);
            }
        }

        public static IReadOnlyList<GeneExtractionTemplate> Templates
        {
            get
            {
                EnsureLoaded();
                return _templates;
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
            _templates = new List<GeneExtractionTemplate>();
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
                        GeneExtractionTemplate template = ReadTemplate(node);
                        if (template != null)
                        {
                            _templates.Add(template);
                        }
                    }
                }
                if (_templates.Count > 0)
                {
                    int maxId = 0;
                    foreach (GeneExtractionTemplate template in _templates)
                    {
                        if (template.id > maxId)
                        {
                            maxId = template.id;
                        }
                    }
                    if (_nextId <= maxId)
                    {
                        _nextId = maxId + 1;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error(PrisonerPanelRethemedMod.LogTag + " 读取基因提取方案模板失败: " + e);
                Notify("PrisonerPanelRethemed.Gene.Templates.LoadFailed");
                _templates = new List<GeneExtractionTemplate>();
                _nextId = 1;
            }
        }

        public static GeneExtractionTemplate AddFrom(string name, IEnumerable<GeneDef> genes, bool skipStoredInBank)
        {
            EnsureLoaded();
            GeneExtractionTemplate template = new GeneExtractionTemplate
            {
                id = _nextId++,
                label = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim(),
                geneDefNames = CollectDefNames(genes),
                skipStoredInBank = skipStoredInBank
            };
            _templates.Add(template);
            Save();
            return template;
        }

        public static void Overwrite(GeneExtractionTemplate template, IEnumerable<GeneDef> genes, bool skipStoredInBank)
        {
            EnsureLoaded();
            if (template == null)
            {
                return;
            }
            template.geneDefNames = CollectDefNames(genes);
            template.skipStoredInBank = skipStoredInBank;
            Save();
        }

        public static void Remove(GeneExtractionTemplate template)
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
                XmlElement root = document.CreateElement("GeneTemplates");
                document.AppendChild(root);
                AppendText(document, root, "dataVersion", 1.ToString(CultureInfo.InvariantCulture));
                AppendText(document, root, "nextId", _nextId.ToString(CultureInfo.InvariantCulture));
                XmlElement templatesElement = document.CreateElement("templates");
                root.AppendChild(templatesElement);
                foreach (GeneExtractionTemplate template in _templates)
                {
                    if (template == null)
                    {
                        continue;
                    }
                    XmlElement templateElement = document.CreateElement("li");
                    templatesElement.AppendChild(templateElement);
                    AppendText(document, templateElement, "id", template.id.ToString(CultureInfo.InvariantCulture));
                    AppendText(document, templateElement, "label", template.label ?? string.Empty);
                    AppendText(document, templateElement, "skipStoredInBank", template.skipStoredInBank ? "true" : "false");
                    XmlElement genesElement = document.CreateElement("genes");
                    templateElement.AppendChild(genesElement);
                    if (template.geneDefNames != null)
                    {
                        foreach (string geneDefName in template.geneDefNames)
                        {
                            if (string.IsNullOrEmpty(geneDefName))
                            {
                                continue;
                            }
                            XmlElement item = document.CreateElement("li");
                            item.InnerText = geneDefName;
                            genesElement.AppendChild(item);
                        }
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
                Log.Error(PrisonerPanelRethemedMod.LogTag + " 保存基因提取方案模板失败: " + e);
                Notify("PrisonerPanelRethemed.Gene.Templates.SaveFailed");
            }
        }

        private static List<string> CollectDefNames(IEnumerable<GeneDef> genes)
        {
            List<string> names = new List<string>();
            if (genes == null)
            {
                return names;
            }
            HashSet<string> seen = new HashSet<string>();
            foreach (GeneDef gene in genes)
            {
                string defName = gene?.defName;
                if (string.IsNullOrEmpty(defName) || !seen.Add(defName))
                {
                    continue;
                }
                names.Add(defName);
            }
            return names;
        }

        private static void Notify(string messageKey)
        {
            if (Current.ProgramState == ProgramState.Playing)
            {
                Messages.Message(messageKey.Translate(), MessageTypeDefOf.RejectInput, historical: false);
            }
        }

        private static GeneExtractionTemplate ReadTemplate(XmlNode node)
        {
            try
            {
                int id = ParseInt(ChildText(node, "id"), 0);
                string label = ChildText(node, "label") ?? string.Empty;
                bool skipStoredInBank = string.Equals(ChildText(node, "skipStoredInBank"), "true", StringComparison.OrdinalIgnoreCase);
                GeneExtractionTemplate template = new GeneExtractionTemplate
                {
                    id = id,
                    label = label,
                    skipStoredInBank = skipStoredInBank
                };
                XmlElement genesElement = (node as XmlElement)?["genes"];
                if (genesElement != null)
                {
                    foreach (XmlNode itemNode in genesElement.ChildNodes)
                    {
                        if (itemNode.NodeType != XmlNodeType.Element)
                        {
                            continue;
                        }
                        string defName = itemNode.InnerText;
                        if (!string.IsNullOrWhiteSpace(defName))
                        {
                            template.geneDefNames.Add(defName.Trim());
                        }
                    }
                }
                return template;
            }
            catch (Exception e)
            {
                Log.Error(PrisonerPanelRethemedMod.LogTag + " 读取单个基因提取方案模板失败: " + e);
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

        private static void AppendText(XmlDocument document, XmlElement parent, string name, string text)
        {
            XmlElement element = document.CreateElement(name);
            element.InnerText = text ?? string.Empty;
            parent.AppendChild(element);
        }
    }
}
