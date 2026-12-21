using System.Text.RegularExpressions;

using SharpYaml.Model;

using Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;

using Path = System.IO.Path;

namespace Shimakaze.Sdk.Ra2lyn.Rules.Compiler;

/// <summary>
/// Standard v1 <c>INI Docs</c> 规则编译器：按引擎将 Markdown + YAML Frontmatter 分别编译为
/// <c>{engine}.json</c>（<see cref="RuleBundle"/>）与可选的 <c>{engine}.docs.json</c>（<see cref="RuleDocsBundle"/>）。
/// </summary>
public static partial class IniDocsCompiler
{
    private static readonly HashSet<string> ApprovedCrossGroupRefs =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "sound.Sound",
        "eva.EvaEvent",
    ];

    /// <summary>
    /// 编译指定 <c>INI Docs</c> 根目录，按引擎产出各自独立的规则包并执行跨引擎静态自检。
    /// </summary>
    public static async Task<RuleCompileResult> CompileAsync(DirectoryInfo rootDirectory, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rootDirectory);

        if (!rootDirectory.Exists)
            throw new DirectoryNotFoundException($"INI Docs 目录不存在: {rootDirectory.FullName}");

        CompileState state = new(rootDirectory.FullName);
        await state.ExecuteAsync(cancellationToken);
        return state.BuildResult();
    }

    [GeneratedRegex(@"\{([A-Za-z0-9_]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();

    private sealed class CompileState(string rootPath)
    {
        private readonly string _rootPath = Path.GetFullPath(rootPath);
        private readonly Dictionary<string, RuleBundle> _bundles = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly Dictionary<string, RuleDocsBundle> _docs = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly List<RuleCompileDiagnostic> _diagnostics = [];

        // 跨引擎共享符号表，用于解析目录映射与静态自检
        private readonly Dictionary<string, SectionDirectoryInfo> _sectionDirs = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly Dictionary<string, Dictionary<string, string>> _sectionRoles = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly Dictionary<string, RuleTypeEntry> _allTypes = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly Dictionary<string, Dictionary<string, RuleSectionEntry>> _allSections = [with(StringComparer.OrdinalIgnoreCase)];

        public async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            string rootReadMe = Path.Combine(_rootPath, "ReadMe.md");
            if (!File.Exists(rootReadMe))
            {
                ReportError("RUL001", "缺少根目录 ReadMe.md（kind: workspace）", "ReadMe.md");
                return;
            }

            var rootDoc = await ReadDocSafeAsync(rootReadMe, cancellationToken);
            if (rootDoc.Frontmatter is null)
            {
                ReportError("RUL001", "根目录 ReadMe.md 缺少 YAML Frontmatter", "ReadMe.md");
                return;
            }

            var engines = rootDoc.Frontmatter.GetStringList("engines");
            if (engines.Count is 0)
            {
                ReportError("RUL002", "根目录 ReadMe.md 未声明 engines 列表", "ReadMe.md");
                return;
            }

            List<LayerPlan> layerPlans = [];
            int nextOrder = 0;

            foreach (string engineName in engines)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RuleBundle engineBundle = new();
                RuleDocsBundle engineDocs = new();
                _bundles[engineName] = engineBundle;
                _docs[engineName] = engineDocs;

                await CollectEngineLayersAsync(engineName, engineBundle, layerPlans, () => nextOrder++, cancellationToken);
            }

            foreach (var layer in layerPlans)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await ProcessLayerAsync(layer, cancellationToken);
            }

            ValidateAllBundles();
        }

        public RuleCompileResult BuildResult() => new(_bundles, _docs, _diagnostics);

        private async Task CollectEngineLayersAsync(
            string engineName,
            RuleBundle engineBundle,
            List<LayerPlan> layerPlans,
            Func<int> allocateOrder,
            CancellationToken cancellationToken)
        {
            string engineDir = Path.Combine(_rootPath, engineName);
            string engineReadMe = Path.Combine(engineDir, "ReadMe.md");
            if (!File.Exists(engineReadMe))
            {
                ReportError("RUL003", $"引擎目录 '{engineName}' 缺少 ReadMe.md", GetRelativePath(engineReadMe));
                return;
            }

            var doc = await ReadDocSafeAsync(engineReadMe, cancellationToken);
            if (doc.Frontmatter is not { } fm)
            {
                ReportError("RUL003", $"'{engineName}/ReadMe.md' 缺少 YAML Frontmatter", GetRelativePath(engineReadMe));
                return;
            }

            string? kind = fm.GetString("kind");
            if (string.Equals(kind, "layer", StringComparison.OrdinalIgnoreCase))
            {
                string define = fm.GetString("define") ?? engineName.ToUpperInvariant();
                var implies = fm.GetStringList("implies");
                RegisterDefines(engineBundle, define, implies);

                layerPlans.Add(new LayerPlan(engineName, engineDir, define, allocateOrder(), doc));
                return;
            }

            if (!string.Equals(kind, "engine", StringComparison.OrdinalIgnoreCase))
            {
                ReportError("RUL004", $"'{engineName}/ReadMe.md' 的 kind 应为 'engine' 或 'layer'，实际为 '{kind}'", GetRelativePath(engineReadMe));
                return;
            }

            string engineDefine = fm.GetString("define") ?? engineName.ToUpperInvariant();
            var requires = fm.GetStringList("requires");
            RegisterDefines(engineBundle, engineDefine, requires);

            var layersSeq = fm.GetSequence("layers");
            if (layersSeq is null || layersSeq.Count is 0)
            {
                ReportWarning("RUL005", $"引擎 '{engineName}' 未声明 layers 列表", GetRelativePath(engineReadMe));
                return;
            }

            List<string> accumulated = [engineDefine, .. requires];
            foreach (var item in layersSeq)
            {
                if (item is not YamlMapping layerMap)
                    continue;

                string? subPath = layerMap.GetString("path");
                string? layerDefine = layerMap.GetString("define");
                if (string.IsNullOrWhiteSpace(subPath) || string.IsNullOrWhiteSpace(layerDefine))
                {
                    ReportError("RUL006", $"引擎 '{engineName}' 中存在缺少 path 或 define 的 layer 项", GetRelativePath(engineReadMe));
                    continue;
                }

                RegisterDefines(engineBundle, layerDefine, accumulated);
                accumulated = [.. accumulated, layerDefine];

                string layerDir = Path.Combine(engineDir, subPath);
                if (!Directory.Exists(layerDir))
                {
                    ReportError("RUL007", $"层目录不存在: '{engineName}/{subPath}'", GetRelativePath(engineReadMe));
                    continue;
                }

                layerPlans.Add(new LayerPlan(engineName, layerDir, layerDefine, allocateOrder(), PreloadedReadMe: null));
            }
        }

        private async Task ProcessLayerAsync(LayerPlan layer, CancellationToken cancellationToken)
        {
            var bundle = _bundles[layer.EngineName];
            var docs = _docs[layer.EngineName];

            string layerReadMePath = Path.Combine(layer.Directory, "ReadMe.md");
            var layerDoc = layer.PreloadedReadMe;
            if (layerDoc is null && File.Exists(layerReadMePath))
                layerDoc = await ReadDocSafeAsync(layerReadMePath, cancellationToken);

            if (layerDoc?.Frontmatter is { } layerFm)
            {
                var extraImplies = layerFm.GetStringList("implies");
                if (extraImplies.Count > 0)
                    RegisterDefines(bundle, layer.Define, extraImplies);

                ProcessLayerGroups(bundle, layerFm, layer, GetRelativePath(layerReadMePath));
            }

            string typesDir = Path.Combine(layer.Directory, "Types");
            if (Directory.Exists(typesDir))
            {
                foreach (string typeFile in Directory.EnumerateFiles(typesDir, "*.md").Order(StringComparer.OrdinalIgnoreCase))
                {
                    if (string.Equals(Path.GetFileName(typeFile), "ReadMe.md", StringComparison.OrdinalIgnoreCase))
                        continue;

                    await ProcessTypeFileAsync(bundle, docs, typeFile, layer, cancellationToken);
                }
            }

            List<string> subDirs = [.. Directory.EnumerateDirectories(layer.Directory)
                .Where(static dir => !string.Equals(Path.GetFileName(dir), "Types", StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase)];

            foreach (string sectionDir in subDirs)
            {
                string sectionReadMe = Path.Combine(sectionDir, "ReadMe.md");
                if (File.Exists(sectionReadMe))
                    await ProcessSectionReadMeAsync(bundle, docs, sectionDir, sectionReadMe, layer, cancellationToken);
            }

            foreach (string sectionDir in subDirs)
            {
                foreach (string keyFile in Directory.EnumerateFiles(sectionDir, "*.md").Order(StringComparer.OrdinalIgnoreCase))
                {
                    if (string.Equals(Path.GetFileName(keyFile), "ReadMe.md", StringComparison.OrdinalIgnoreCase))
                        continue;

                    await ProcessKeyFileAsync(bundle, docs, sectionDir, keyFile, layer, cancellationToken);
                }
            }
        }

        private void ProcessLayerGroups(RuleBundle bundle, YamlMapping layerFm, LayerPlan layer, string relPath)
        {
            var groupsMap = layerFm.GetMapping("groups");
            if (groupsMap is null)
                return;

            foreach (var groupPair in groupsMap)
            {
                if (groupPair.Key is not YamlValue groupKey || groupPair.Value is not YamlMapping groupMap)
                    continue;

                string groupName = groupKey.Value;
                var group = GetOrCreateGroup(bundle, groupName);

                if (groupMap.GetMapping("registries") is { } registriesMap)
                {
                    foreach (var regPair in registriesMap)
                    {
                        if (regPair.Key is not YamlValue regName || regPair.Value is not YamlMapping regMap)
                            continue;

                        string? elementExpr = regMap.GetString("element");
                        if (elementExpr is null || !TryParseValueType(elementExpr, relPath, out var elementNode))
                            continue;

                        group.Registries[regName.Value] = new RuleRegistryEntry
                        {
                            Element = elementNode!,
                            When = regMap.GetString("when") ?? layer.Define,
                            Order = layer.Order,
                        };
                    }
                }

                if (groupMap.GetMapping("enumSections") is { } enumSectionsMap)
                {
                    foreach (var esPair in enumSectionsMap)
                    {
                        if (esPair.Key is not YamlValue esName || esPair.Value is not YamlMapping esMap)
                            continue;

                        group.EnumSections[esName.Value] = ParseEnumSectionEntry(esMap, layer, relPath);
                    }
                }

                if (groupMap.GetSequence("discover") is { } discoverSeq)
                {
                    foreach (var item in discoverSeq)
                    {
                        if (item is YamlMapping discMap && ParseDiscoverEntry(discMap, fromSection: null, layer, relPath) is { } entry)
                            group.Discover.Add(entry);
                    }
                }
            }
        }

        private async Task ProcessTypeFileAsync(
            RuleBundle bundle,
            RuleDocsBundle docs,
            string filePath,
            LayerPlan layer,
            CancellationToken cancellationToken)
        {
            string relPath = GetRelativePath(filePath);
            var doc = await ReadDocSafeAsync(filePath, cancellationToken);
            if (doc.Frontmatter is not { } fm)
            {
                ReportError("RUL010", "类型文档缺少 YAML Frontmatter", relPath);
                return;
            }

            string typeName = fm.GetString("name") ?? Path.GetFileNameWithoutExtension(filePath);
            string kind = fm.GetString("kind") ?? "enum";
            string action = fm.GetString("action") ?? "add";
            string when = fm.GetString("when") ?? layer.Define;

            RuleTypeEntry entry;
            if (string.Equals(action, "extend", StringComparison.OrdinalIgnoreCase)
                && bundle.Types.TryGetValue(typeName, out var existingInBundle))
            {
                entry = existingInBundle;
            }
            else
            {
                entry = new RuleTypeEntry
                {
                    Kind = kind,
                    Base = fm.GetString("base"),
                    Separator = fm.GetString("separator"),
                    Min = fm.GetDouble("min"),
                    Max = fm.GetDouble("max"),
                    When = when,
                    Order = layer.Order,
                };
                bundle.Types[typeName] = entry;
            }

            var extensions = fm.GetStringList("extensions");
            if (extensions.Count > 0)
            {
                entry.Extensions ??= [];
                foreach (string ext in extensions)
                {
                    if (!entry.Extensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                        entry.Extensions.Add(ext);
                }
            }

            if (fm.GetMapping("values") is { } valuesMap)
            {
                entry.Values ??= [];
                foreach (var pair in valuesMap)
                {
                    if (pair.Key is YamlValue k)
                        entry.Values[k.Value] = pair.Value is YamlValue v ? v.Value : string.Empty;
                }
            }

            if (fm.GetMapping("dynamicFrom") is { } dynMap)
            {
                string? dynGroup = dynMap.GetString("group");
                string? dynSection = dynMap.GetString("section");
                string? dynFrom = dynMap.GetString("from");
                if (dynGroup is not null && dynSection is not null && dynFrom is not null)
                {
                    entry.DynamicFrom ??= [];
                    entry.DynamicFrom.Add(new DynamicEnumSource
                    {
                        Group = dynGroup,
                        Section = dynSection,
                        From = dynFrom,
                        When = when,
                    });
                }
            }

            if (fm.GetSequence("fields") is { } fieldsSeq)
            {
                List<RuleTupleField> fields = [];
                foreach (var item in fieldsSeq)
                {
                    if (item is not YamlMapping fieldMap)
                        continue;

                    string? fieldName = fieldMap.GetString("name");
                    string? fieldTypeExpr = fieldMap.GetString("valueType") ?? fieldMap.GetString("type");
                    if (fieldName is null || fieldTypeExpr is null)
                        continue;

                    if (!TryParseValueType(fieldTypeExpr, relPath, out var fieldTypeNode))
                        continue;

                    fields.Add(new RuleTupleField
                    {
                        Name = fieldName,
                        ValueType = fieldTypeNode!,
                        Min = fieldMap.GetDouble("min"),
                        Max = fieldMap.GetDouble("max"),
                    });
                }

                if (fields.Count > 0)
                    entry.Fields = fields;
            }

            if (!_allTypes.ContainsKey(typeName))
                _allTypes[typeName] = entry;

            AddDocEntry(docs.Types, typeName, doc.Body, fm.GetString("docsUrl"), when, layer.Order, relPath);
        }

        private async Task ProcessSectionReadMeAsync(
            RuleBundle bundle,
            RuleDocsBundle docs,
            string sectionDir,
            string readMePath,
            LayerPlan layer,
            CancellationToken cancellationToken)
        {
            string relPath = GetRelativePath(readMePath);
            var doc = await ReadDocSafeAsync(readMePath, cancellationToken);
            if (doc.Frontmatter is not { } fm)
            {
                ReportError("RUL011", "节目录 ReadMe.md 缺少 YAML Frontmatter", relPath);
                return;
            }

            string dirName = Path.GetFileName(sectionDir);
            string role = fm.GetString("role") ?? "entity";
            string canonicalId = role is "global" or "registry" or "enumSection"
                ? fm.GetString("section") ?? dirName
                : fm.GetString("id") ?? dirName;
            string when = fm.GetString("when") ?? layer.Define;
            var groups = fm.GetStringList("groups");
            if (groups.Count is 0)
                groups = ["rule"];

            _sectionDirs[dirName] = new SectionDirectoryInfo(role, canonicalId);

            if (role is "enumSection")
            {
                foreach (string groupName in groups)
                {
                    var group = GetOrCreateGroup(bundle, groupName);
                    group.EnumSections[canonicalId] = ParseEnumSectionEntry(fm, layer, relPath);
                    RecordSectionRole(groupName, canonicalId, role);
                }

                AddDocEntry(docs.Sections, canonicalId, doc.Body, fm.GetString("docsUrl"), when, layer.Order, relPath);
                return;
            }

            if (role is "registry")
            {
                string? elementExpr = fm.GetString("element");
                if (elementExpr is not null && TryParseValueType(elementExpr, relPath, out var elementNode))
                {
                    foreach (string groupName in groups)
                    {
                        var group = GetOrCreateGroup(bundle, groupName);
                        group.Registries[canonicalId] = new RuleRegistryEntry
                        {
                            Element = elementNode!,
                            When = when,
                            Order = layer.Order,
                        };
                        RecordSectionRole(groupName, canonicalId, role);
                    }
                }

                AddDocEntry(docs.Sections, canonicalId, doc.Body, fm.GetString("docsUrl"), when, layer.Order, relPath);
                return;
            }

            string? extends = fm.GetString("extends");
            string? registeredBy = fm.GetString("registeredBy");
            List<RuleDiscoverEntry>? sectionDiscover = null;
            if (fm.GetSequence("discover") is { } discSeq)
            {
                sectionDiscover = [];
                foreach (var item in discSeq)
                {
                    if (item is YamlMapping discMap && ParseDiscoverEntry(discMap, canonicalId, layer, relPath) is { } entry)
                        sectionDiscover.Add(entry);
                }
            }

            foreach (string groupName in groups)
            {
                var group = GetOrCreateGroup(bundle, groupName);
                var targetDict = role is "global" ? group.Globals : group.Sections;
                if (!targetDict.TryGetValue(canonicalId, out var sectionEntry))
                {
                    sectionEntry = new RuleSectionEntry
                    {
                        Role = role,
                        Extends = extends,
                        RegisteredBy = registeredBy,
                        When = when,
                        Order = layer.Order,
                        Discover = sectionDiscover is { Count: > 0 } ? [.. sectionDiscover] : null,
                    };
                    targetDict[canonicalId] = sectionEntry;
                }
                else
                {
                    if (extends is not null)
                        sectionEntry.Extends = extends;

                    if (registeredBy is not null)
                        sectionEntry.RegisteredBy = registeredBy;

                    if (sectionDiscover is { Count: > 0 })
                    {
                        sectionEntry.Discover ??= [];
                        sectionEntry.Discover.AddRange(sectionDiscover);
                    }
                }

                RecordSectionRole(groupName, canonicalId, role);
                if (role is not "global")
                    RecordGlobalSection(groupName, canonicalId, sectionEntry);

                if (registeredBy is not null && string.Equals(groupName, "rule", StringComparison.OrdinalIgnoreCase))
                {
                    group.Registries[registeredBy] = new RuleRegistryEntry
                    {
                        Element = ValueTypeNode.Ref(group: null, target: canonicalId),
                        When = when,
                        Order = layer.Order,
                    };
                    RecordSectionRole(groupName, registeredBy, "registry");
                }
            }

            AddDocEntry(docs.Sections, canonicalId, doc.Body, fm.GetString("docsUrl"), when, layer.Order, relPath);
        }

        private async Task ProcessKeyFileAsync(
            RuleBundle bundle,
            RuleDocsBundle docs,
            string sectionDir,
            string keyFilePath,
            LayerPlan layer,
            CancellationToken cancellationToken)
        {
            string relPath = GetRelativePath(keyFilePath);
            var doc = await ReadDocSafeAsync(keyFilePath, cancellationToken);
            if (doc.Frontmatter is not { } fm)
            {
                ReportError("RUL020", "键文档缺少 YAML Frontmatter", relPath);
                return;
            }

            string fileName = Path.GetFileName(keyFilePath);
            (string inferredKey, string inferredGroup) = ParseKeyFileName(fileName);

            string dirName = Path.GetFileName(sectionDir);
            string groupName = fm.GetString("group") ?? inferredGroup;
            string keyName = fm.GetString("key") ?? inferredKey;

            string sectionId;
            string sectionRole;
            if (fm.GetString("section") is { Length: > 0 } explicitSection)
            {
                sectionId = explicitSection;
                sectionRole = _sectionDirs.TryGetValue(explicitSection, out var explicitInfo) ? explicitInfo.Role : "entity";
            }
            else if (_sectionDirs.TryGetValue(dirName, out var dirInfo))
            {
                sectionId = dirInfo.CanonicalId;
                sectionRole = dirInfo.Role;
            }
            else
            {
                sectionId = dirName;
                sectionRole = "entity";
            }

            string? rawAction = fm.GetString("action");
            string? normalizedAction = string.Equals(rawAction, "add", StringComparison.OrdinalIgnoreCase) ? null : rawAction;
            string when = fm.GetString("when") ?? layer.Define;

            ValueTypeNode? valueTypeNode = null;
            string? valueTypeExpr = fm.GetString("valueType");
            if (valueTypeExpr is not null)
            {
                if (!TryParseValueType(valueTypeExpr, relPath, out valueTypeNode))
                    return;
            }
            else if (normalizedAction is not ("remove" or "deprecate"))
            {
                ReportError("RUL021", "键文档缺少必填字段 valueType", relPath);
                return;
            }

            var paramBindings = ParseParams(fm.GetMapping("params"), relPath);
            bool isPatternKey = keyName.Contains('{') && keyName.Contains('}');
            if (isPatternKey)
            {
                foreach (Match match in PlaceholderRegex().Matches(keyName))
                {
                    string placeholder = match.Groups[1].Value;
                    if (paramBindings is null || !paramBindings.ContainsKey(placeholder))
                        ReportError("RUL022", $"参数化键 '{keyName}' 的占位符 '{{{placeholder}}}' 缺少对应的 params 定义", relPath);
                }
            }

            RuleKeyEntry keyEntry = new()
            {
                ValueType = valueTypeNode,
                Action = normalizedAction,
                When = when,
                Order = layer.Order,
                Params = paramBindings,
                Separator = fm.GetString("separator"),
                Min = fm.GetDouble("min"),
                Max = fm.GetDouble("max"),
                MinItems = fm.GetInt("minItems"),
                MaxItems = fm.GetInt("maxItems"),
                Pattern = fm.GetString("pattern"),
                Default = fm.GetString("default"),
                AllowEmpty = fm.GetBool("allowEmpty"),
                ReplacedBy = fm.GetString("replacedBy"),
                DocsUrl = fm.GetString("docsUrl"),
                Source = relPath,
            };

            var group = GetOrCreateGroup(bundle, groupName);
            var sectionDict = sectionRole is "global" ? group.Globals : group.Sections;
            if (!sectionDict.TryGetValue(sectionId, out var sectionEntry))
            {
                sectionEntry = new RuleSectionEntry
                {
                    Role = sectionRole,
                    When = when,
                    Order = layer.Order,
                };
                sectionDict[sectionId] = sectionEntry;
                RecordSectionRole(groupName, sectionId, sectionRole);
                if (sectionRole is not "global")
                    RecordGlobalSection(groupName, sectionId, sectionEntry);
            }

            Dictionary<string, List<RuleKeyEntry>> keyDict;
            if (isPatternKey)
            {
                sectionEntry.PatternKeys ??= [];
                keyDict = sectionEntry.PatternKeys;
            }
            else
            {
                keyDict = sectionEntry.Keys;
            }

            if (!keyDict.TryGetValue(keyName, out var entries))
            {
                entries = [];
                keyDict[keyName] = entries;
            }

            entries.Add(keyEntry);

            string docKey = $"{groupName}/{sectionId}/{keyName}";
            AddDocEntry(docs.Keys, docKey, doc.Body, keyEntry.DocsUrl, when, layer.Order, relPath);
        }

        private void ValidateAllBundles()
        {
            foreach (var bundle in _bundles.Values)
            {
                foreach ((string groupName, var group) in bundle.Groups)
                {
                    foreach ((string sectionId, var section) in group.Sections)
                    {
                        if (section.Extends is not null)
                            ValidateInheritance(groupName, sectionId);

                        ValidateSectionKeys(groupName, section);
                        if (section.Discover is not null)
                        {
                            foreach (var disc in section.Discover)
                                ValidateValueTypeNode(groupName, disc.Target, sourcePath: null);
                        }
                    }

                    foreach ((string _, var globalSection) in group.Globals)
                        ValidateSectionKeys(groupName, globalSection);

                    foreach ((string _, var registry) in group.Registries)
                        ValidateValueTypeNode(groupName, registry.Element, sourcePath: null);

                    foreach (var disc in group.Discover)
                        ValidateValueTypeNode(groupName, disc.Target, sourcePath: null);
                }
            }
        }

        private void ValidateInheritance(string groupName, string startId)
        {
            if (!_allSections.TryGetValue(groupName, out var sections)
                || !sections.TryGetValue(startId, out var start))
            {
                return;
            }

            HashSet<string> visited = [with(StringComparer.OrdinalIgnoreCase), startId];
            string? current = start.Extends;
            while (current is not null)
            {
                if (!sections.TryGetValue(current, out var parent))
                {
                    if (!_allSections.TryGetValue("rule", out var ruleSections)
                        || !ruleSections.ContainsKey(current))
                    {
                        ReportError("RUL030", $"组 '{groupName}' 中节 '{startId}' 的基类 '{current}' 未定义");
                    }

                    return;
                }

                if (!visited.Add(current))
                {
                    ReportError("RUL031", $"组 '{groupName}' 中节 '{startId}' 存在循环继承（经过 '{current}'）");
                    return;
                }

                current = parent.Extends;
            }
        }

        private void ValidateSectionKeys(string groupName, RuleSectionEntry section)
        {
            foreach ((string _, var entries) in section.Keys)
            {
                foreach (var entry in entries)
                    ValidateKeyEntry(groupName, entry);
            }

            if (section.PatternKeys is not null)
            {
                foreach ((string _, var entries) in section.PatternKeys)
                {
                    foreach (var entry in entries)
                        ValidateKeyEntry(groupName, entry);
                }
            }
        }

        private void ValidateKeyEntry(string groupName, RuleKeyEntry entry)
        {
            if (entry.ValueType is not null)
                ValidateValueTypeNode(groupName, entry.ValueType, entry.Source);

            if (entry.Params is not null)
            {
                foreach ((string paramName, var binding) in entry.Params)
                {
                    if (string.Equals(binding.ValueType, "int", StringComparison.Ordinal))
                        continue;

                    if (!_allTypes.TryGetValue(binding.ValueType, out var typeEntry)
                        || !string.Equals(typeEntry.Kind, "enum", StringComparison.OrdinalIgnoreCase))
                    {
                        ReportError("RUL032", $"参数 '{paramName}' 绑定了无效类型 '{binding.ValueType}'（需为 int 或已定义枚举）", entry.Source);
                    }
                }
            }
        }

        private void ValidateValueTypeNode(string currentGroup, ValueTypeNode node, string? sourcePath)
        {
            switch (node.Kind)
            {
                case "primitive":
                case "literal":
                    break;

                case "named":
                    if (node.Name is null || !_allTypes.ContainsKey(node.Name))
                        ReportError("RUL033", $"引用了未定义的命名类型 '{node.Name}'", sourcePath);
                    break;

                case "list":
                    if (node.Element is not null)
                        ValidateValueTypeNode(currentGroup, node.Element, sourcePath);
                    break;

                case "union":
                    if (node.Items is not null)
                    {
                        foreach (var item in node.Items)
                            ValidateValueTypeNode(currentGroup, item, sourcePath);
                    }

                    break;

                case "ref":
                    ValidateRefTarget(currentGroup, node.Group, node.Target, sourcePath);
                    break;
            }
        }

        private void ValidateRefTarget(string currentGroup, string? targetGroup, string? targetId, string? sourcePath)
        {
            if (string.IsNullOrEmpty(targetId))
                return;

            string resolvedGroup = targetGroup ?? currentGroup;
            string qualified = $"{resolvedGroup}.{targetId}";
            if (ApprovedCrossGroupRefs.Contains(qualified))
                return;

            if (_sectionRoles.TryGetValue(resolvedGroup, out var groupRoles)
                && groupRoles.TryGetValue(targetId, out string? role))
            {
                if (role is "global")
                    ReportError("RUL034", $"ref({qualified}) 不允许引用 global 单例节", sourcePath);

                return;
            }

            if (targetGroup is null
                && !string.Equals(currentGroup, "rule", StringComparison.OrdinalIgnoreCase)
                && _sectionRoles.TryGetValue("rule", out var ruleRoles)
                && ruleRoles.TryGetValue(targetId, out string? ruleRole)
                && ruleRole is "entity" or "abstract")
            {
                return;
            }

            ReportError("RUL035", $"ref({(targetGroup is null ? targetId : qualified)}) 指向了未定义的节类型", sourcePath);
        }

        private RuleEnumSectionEntry ParseEnumSectionEntry(YamlMapping map, LayerPlan layer, string relPath)
        {
            ValueTypeNode? keyType = null;
            if (map.GetString("keyType") is { } kt)
                TryParseValueType(kt, relPath, out keyType);

            ValueTypeNode? valueType = null;
            if (map.GetString("valueType") is { } vt)
                TryParseValueType(vt, relPath, out valueType);

            EnumExportRule? exportRule = null;
            if (map.GetMapping("exportsEnum") is { } expMap)
            {
                string? target = expMap.GetString("target");
                string? from = expMap.GetString("from");
                if (target is not null && from is not null)
                    exportRule = new EnumExportRule { Target = target, From = from };
            }

            return new RuleEnumSectionEntry
            {
                KeyType = keyType,
                ValueType = valueType,
                ExportsEnum = exportRule,
                When = map.GetString("when") ?? layer.Define,
                Order = layer.Order,
            };
        }

        private RuleDiscoverEntry? ParseDiscoverEntry(YamlMapping map, string? fromSection, LayerPlan layer, string relPath)
        {
            string? key = map.GetString("key");
            string? targetExpr = map.GetString("target");
            if (key is null || targetExpr is null)
                return null;

            if (!TryParseValueType(targetExpr, relPath, out var targetNode))
                return null;

            return new RuleDiscoverEntry
            {
                From = map.GetString("from") ?? fromSection,
                Key = key,
                DefaultValue = map.GetString("defaultValue"),
                Target = targetNode!,
                When = map.GetString("when") ?? layer.Define,
                Order = layer.Order,
            };
        }

        private Dictionary<string, RuleParamBinding>? ParseParams(YamlMapping? paramsMap, string relPath)
        {
            if (paramsMap is null)
                return null;

            Dictionary<string, RuleParamBinding> result = [];
            foreach (var pair in paramsMap)
            {
                if (pair.Key is not YamlValue paramName || pair.Value is not YamlMapping bindingMap)
                    continue;

                string? valueType = bindingMap.GetString("valueType") ?? bindingMap.GetString("type");
                if (string.IsNullOrWhiteSpace(valueType))
                {
                    ReportError("RUL023", $"参数 '{paramName.Value}' 缺少 valueType", relPath);
                    continue;
                }

                result[paramName.Value] = new RuleParamBinding
                {
                    ValueType = valueType,
                    Min = bindingMap.GetInt("min"),
                    Max = bindingMap.GetInt("max"),
                    MaxKey = bindingMap.GetString("maxKey"),
                };
            }

            return result.Count > 0 ? result : null;
        }

        private bool TryParseValueType(string expression, string relPath, out ValueTypeNode? node)
        {
            if (ValueTypeParser.TryParse(expression, out node, out string? error))
                return true;

            ReportError("RUL024", $"无效的 valueType '{expression}': {error}", relPath);
            return false;
        }

        private async Task<MarkdownDocument> ReadDocSafeAsync(string filePath, CancellationToken cancellationToken)
        {
            try
            {
                return await MarkdownFrontmatter.ParseFileAsync(filePath, cancellationToken);
            }
            catch (Exception ex)
            {
                ReportError("RUL000", $"解析 Markdown/YAML 失败: {ex.Message}", GetRelativePath(filePath));
                return new MarkdownDocument(null, string.Empty);
            }
        }

        private static void RegisterDefines(RuleBundle bundle, string define, IReadOnlyList<string> implies)
        {
            if (!bundle.Defines.TryGetValue(define, out var list))
            {
                list = [];
                bundle.Defines[define] = list;
            }

            foreach (string item in implies)
            {
                if (!string.Equals(item, define, StringComparison.Ordinal)
                    && !list.Contains(item, StringComparer.Ordinal))
                {
                    list.Add(item);
                }
            }
        }

        private static RuleGroupBundle GetOrCreateGroup(RuleBundle bundle, string groupName)
        {
            if (!bundle.Groups.TryGetValue(groupName, out var group))
            {
                group = new RuleGroupBundle();
                bundle.Groups[groupName] = group;
            }

            return group;
        }

        private void RecordSectionRole(string groupName, string sectionId, string role)
        {
            if (!_sectionRoles.TryGetValue(groupName, out var dict))
            {
                dict = [with(StringComparer.OrdinalIgnoreCase)];
                _sectionRoles[groupName] = dict;
            }

            dict[sectionId] = role;
        }

        private void RecordGlobalSection(string groupName, string sectionId, RuleSectionEntry entry)
        {
            if (!_allSections.TryGetValue(groupName, out var dict))
            {
                dict = [with(StringComparer.OrdinalIgnoreCase)];
                _allSections[groupName] = dict;
            }

            if (!dict.ContainsKey(sectionId) || entry.Extends is not null)
                dict[sectionId] = entry;
        }

        private static (string Key, string Group) ParseKeyFileName(string fileName)
        {
            string withoutMd = fileName.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                ? fileName[..^3]
                : fileName;

            int lastDot = withoutMd.LastIndexOf('.');
            if (lastDot > 0 && lastDot < withoutMd.Length - 1)
                return (withoutMd[..lastDot], withoutMd[(lastDot + 1)..]);

            return (withoutMd, "rule");
        }

        private static void AddDocEntry(
            Dictionary<string, List<RuleDocEntry>> target,
            string key,
            string markdown,
            string? docsUrl,
            string when,
            int order,
            string source)
        {
            if (!target.TryGetValue(key, out var list))
            {
                list = [];
                target[key] = list;
            }

            list.Add(new RuleDocEntry
            {
                Summary = MarkdownFrontmatter.ExtractSummary(markdown),
                Markdown = markdown,
                DocsUrl = docsUrl,
                When = when,
                Order = order,
                Source = source,
            });
        }

        private string GetRelativePath(string fullPath)
            => Path.GetRelativePath(_rootPath, fullPath).Replace('\\', '/');

        private void ReportError(string code, string message, string? sourcePath = null)
            => _diagnostics.Add(new RuleCompileDiagnostic(RuleCompileSeverity.Error, code, message, sourcePath));

        private void ReportWarning(string code, string message, string? sourcePath = null)
            => _diagnostics.Add(new RuleCompileDiagnostic(RuleCompileSeverity.Warning, code, message, sourcePath));

        private sealed record class LayerPlan(string EngineName, string Directory, string Define, int Order, MarkdownDocument? PreloadedReadMe);

        private sealed record class SectionDirectoryInfo(string Role, string CanonicalId);
    }
}
