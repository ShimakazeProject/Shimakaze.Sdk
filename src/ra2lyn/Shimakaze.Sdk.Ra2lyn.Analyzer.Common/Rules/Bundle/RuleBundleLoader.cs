namespace Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;

/// <summary>
/// 规则包 JSON 读取器：加载一个或多个规则包（如 <c>vanilla.json</c>、<c>ares.json</c>、<c>phobos.json</c>），
/// 先汇总全部 <c>defines</c> 蕴含表并按 <c>when</c> 条件裁剪，再按顺序合并投影为 <see cref="RuleSet"/>。
/// </summary>
public static class RuleBundleLoader
{
    /// <summary>
    /// 同步读取单个规则包 JSON 文件。
    /// </summary>
    public static RuleSet Read(string path, IReadOnlyList<string>? defines = null)
        => ReadFilesAsync([Path.GetFullPath(path)], defines).GetAwaiter().GetResult();

    /// <summary>
    /// 依次读取多个规则包 JSON 文件，跨包汇总 <c>defines</c> 蕴含表后合并到同一个 <see cref="RuleSet"/>。
    /// </summary>
    public static async Task<RuleSet> ReadFilesAsync(
        IReadOnlyList<string> paths,
        IReadOnlyList<string>? defines = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(paths);

        List<RuleBundle> bundles = [with(paths.Count)];
        foreach (string path in paths)
        {
            await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            var bundle = await RuleBundleSerializer.DeserializeAsync(stream, cancellationToken);
            if (bundle is not null)
                bundles.Add(bundle);
        }

        return LoadBundles(bundles, defines);
    }

    /// <summary>
    /// 将多个内存中的 <see cref="RuleBundle"/> 汇总 <c>defines</c> 蕴含表并按顺序合并为 <see cref="RuleSet"/>。
    /// </summary>
    public static RuleSet LoadBundles(IReadOnlyList<RuleBundle> bundles, IReadOnlyList<string>? defines = null)
    {
        ArgumentNullException.ThrowIfNull(bundles);

        var mergedImplies = MergeDefines(bundles);
        var activeDefines = ExpandDefines(mergedImplies, defines);

        RuleSet target = new();
        foreach (var bundle in bundles)
            ApplyBundleWithActiveDefines(target, bundle, activeDefines);

        return target;
    }

    /// <summary>
    /// 将单个内存中的 <see cref="RuleBundle"/> 按指定 <paramref name="defines"/> 裁剪并投影到 <paramref name="target"/>。
    /// </summary>
    public static void ApplyBundle(RuleSet target, RuleBundle bundle, IReadOnlyList<string>? defines = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(bundle);

        var activeDefines = ExpandDefines(bundle.Defines, defines);
        ApplyBundleWithActiveDefines(target, bundle, activeDefines);
    }

    private static void ApplyBundleWithActiveDefines(
        RuleSet target,
        RuleBundle bundle,
        HashSet<string> activeDefines)
    {
        var defaultGroup = GetOrCreateGroup(target, RuleSetLookup.DefaultGroupName);

        foreach ((string typeName, var typeEntry) in bundle.Types)
        {
            if (!EvaluateWhen(typeEntry.When, activeDefines))
                continue;

            if (string.Equals(typeEntry.Kind, "enum", StringComparison.OrdinalIgnoreCase))
            {
                if (!defaultGroup.Enums.TryGetValue(typeName, out var enumDef))
                {
                    enumDef = new EnumDefinition { Name = typeName };
                    defaultGroup.Enums[typeName] = enumDef;
                }

                if (typeEntry.Values is not null)
                {
                    foreach (string val in typeEntry.Values.Keys)
                    {
                        if (!enumDef.Values.Contains(val, StringComparer.OrdinalIgnoreCase))
                            enumDef.Values.Add(val);
                    }
                }

                continue;
            }

            TypeDefinition typeDef = new()
            {
                Name = typeName,
                Separator = typeEntry.Separator,
                IsExternal = string.Equals(typeEntry.Kind, "external", StringComparison.OrdinalIgnoreCase),
            };

            if (typeEntry.Fields is not null)
            {
                foreach (var field in typeEntry.Fields)
                    typeDef.Fields.Add(new TypeField(field.Name, ExtractTypeName(field.ValueType)));
            }
            else if (typeEntry.Base is not null)
            {
                typeDef.Fields.Add(new TypeField("Value", typeEntry.Base));
            }

            defaultGroup.Types[typeName] = typeDef;
        }

        foreach ((string groupName, var groupBundle) in bundle.Groups)
        {
            var group = GetOrCreateGroup(target, groupName);

            foreach ((string regName, var reg) in groupBundle.Registries)
            {
                if (!EvaluateWhen(reg.When, activeDefines))
                    continue;

                group.Registries[regName] = new RegistryRule(FormatRef(reg.Element));
            }

            foreach ((string esName, var es) in groupBundle.EnumSections)
            {
                if (!EvaluateWhen(es.When, activeDefines))
                    continue;

                group.EnumSections[esName] = new EnumSectionRule(
                    esName,
                    es.ExportsEnum?.Target,
                    es.ValueType is not null ? ExtractTypeName(es.ValueType) : null,
                    es.ValueType?.Kind is "list" ? "," : null);
            }

            foreach ((string globalName, var globalSection) in groupBundle.Globals)
            {
                if (!EvaluateWhen(globalSection.When, activeDefines))
                    continue;

                group.Globals[globalName] = new GlobalRule(globalName, globalName);
                ApplySection(group, globalName, globalSection, activeDefines);
            }

            foreach ((string sectionId, var section) in groupBundle.Sections)
            {
                if (!EvaluateWhen(section.When, activeDefines))
                    continue;

                ApplySection(group, sectionId, section, activeDefines);
            }

            foreach (var disc in groupBundle.Discover)
            {
                if (!EvaluateWhen(disc.When, activeDefines))
                    continue;

                group.Discover.Add(new DiscoverRule(
                    disc.From,
                    disc.Key,
                    FormatRef(disc.Target),
                    disc.DefaultValue,
                    Min: null,
                    Max: null));
            }
        }
    }

    private static void ApplySection(
        RuleGroup group,
        string sectionId,
        RuleSectionEntry section,
        HashSet<string> activeDefines)
    {
        if (!group.Definitions.TryGetValue(sectionId, out var def))
        {
            def = new SectionDefinitionRule(sectionId);
            group.Definitions[sectionId] = def;
        }

        if (section.Extends is not null)
            def.Base = section.Extends;

        foreach ((string keyName, var entries) in section.Keys)
        {
            var effective = SelectEffectiveKey(entries, activeDefines);
            if (effective is null)
                continue;

            if (string.Equals(effective.Action, "remove", StringComparison.OrdinalIgnoreCase))
            {
                def.Keys.Remove(keyName);
                continue;
            }

            if (effective.ValueType is not null)
            {
                (string typeName, string? listSep) = FlattenValueType(effective.ValueType, effective.Separator);
                def.Keys[keyName] = new KeyRule(typeName, listSep);
            }
        }

        if (section.Discover is not null)
        {
            foreach (var disc in section.Discover)
            {
                if (!EvaluateWhen(disc.When, activeDefines))
                    continue;

                group.Discover.Add(new DiscoverRule(
                    disc.From ?? sectionId,
                    disc.Key,
                    FormatRef(disc.Target),
                    disc.DefaultValue,
                    Min: null,
                    Max: null));
            }
        }
    }

    private static Dictionary<string, List<string>> MergeDefines(IReadOnlyList<RuleBundle> bundles)
    {
        Dictionary<string, List<string>> merged = [with(StringComparer.Ordinal)];
        foreach (var bundle in bundles)
        {
            foreach ((string define, var implies) in bundle.Defines)
            {
                if (!merged.TryGetValue(define, out var list))
                {
                    list = [];
                    merged[define] = list;
                }

                foreach (string item in implies)
                {
                    if (!list.Contains(item, StringComparer.Ordinal))
                        list.Add(item);
                }
            }
        }

        return merged;
    }

    private static RuleKeyEntry? SelectEffectiveKey(List<RuleKeyEntry> entries, HashSet<string> activeDefines)
    {
        RuleKeyEntry? selected = null;
        foreach (var entry in entries)
        {
            if (!EvaluateWhen(entry.When, activeDefines))
                continue;

            if (selected is null || entry.Order >= selected.Order)
                selected = entry;
        }

        return selected;
    }

    private static HashSet<string> ExpandDefines(
        Dictionary<string, List<string>> impliesMap,
        IReadOnlyList<string>? defines)
    {
        HashSet<string> active = [with(StringComparer.Ordinal)];
        Queue<string> queue = new();

        if (defines is null || defines.Count is 0)
        {
            active.Add("VANILLA");
            queue.Enqueue("VANILLA");
        }
        else
        {
            foreach (string define in defines)
            {
                if (active.Add(define))
                    queue.Enqueue(define);
            }
        }

        while (queue.TryDequeue(out string? current))
        {
            if (!impliesMap.TryGetValue(current, out var implied))
                continue;

            foreach (string next in implied)
            {
                if (active.Add(next))
                    queue.Enqueue(next);
            }
        }

        return active;
    }

    private static bool EvaluateWhen(string? expression, HashSet<string> activeDefines)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return true;

        WhenEvaluator evaluator = new(expression, activeDefines);
        return evaluator.Evaluate();
    }

    private static (string TypeName, string? ListSeparator) FlattenValueType(ValueTypeNode node, string? separator)
    {
        if (node.Kind is "list" && node.Element is not null)
            return (ExtractTypeName(node.Element), separator ?? ",");

        if (node.Kind is "union" && node.Items is { Count: > 0 } items)
        {
            foreach (var item in items)
            {
                if (item.Kind is not "literal")
                    return FlattenValueType(item, separator);
            }
        }

        return (ExtractTypeName(node), null);
    }

    private static string ExtractTypeName(ValueTypeNode node)
        => node.Kind switch
        {
            "primitive" or "named" => node.Name ?? "string",
            "ref" => node.Target ?? "string",
            "list" when node.Element is not null => ExtractTypeName(node.Element),
            "union" when node.Items is { Count: > 0 } items =>
                ExtractTypeName(items.FirstOrDefault(static i => i.Kind is not "literal") ?? items[0]),
            _ => "string",
        };

    private static string FormatRef(ValueTypeNode node)
    {
        if (node.Kind is "ref" && node.Target is not null)
            return node.Group is not null ? $"{node.Group}.{node.Target}" : node.Target;

        return ExtractTypeName(node);
    }

    private static RuleGroup GetOrCreateGroup(RuleSet rules, string name)
    {
        if (rules.Groups.TryGetValue(name, out var existing))
            return existing;

        RuleGroup created = new();
        rules.Groups[name] = created;
        return created;
    }

    private ref struct WhenEvaluator(string expression, HashSet<string> defines)
    {
        private readonly string _expr = expression;
        private readonly HashSet<string> _defines = defines;
        private int _pos;

        public bool Evaluate() => ParseOr();

        private bool ParseOr()
        {
            bool left = ParseAnd();
            while (Match("||"))
            {
                bool right = ParseAnd();
                left = left || right;
            }

            return left;
        }

        private bool ParseAnd()
        {
            bool left = ParseUnary();
            while (Match("&&"))
            {
                bool right = ParseUnary();
                left = left && right;
            }

            return left;
        }

        private bool ParseUnary()
        {
            SkipWhitespace();
            if (_pos < _expr.Length && _expr[_pos] == '!')
            {
                _pos++;
                return !ParseUnary();
            }

            if (_pos < _expr.Length && _expr[_pos] == '(')
            {
                _pos++;
                bool value = ParseOr();
                SkipWhitespace();
                if (_pos < _expr.Length && _expr[_pos] == ')')
                    _pos++;

                return value;
            }

            int start = _pos;
            while (_pos < _expr.Length && (char.IsLetterOrDigit(_expr[_pos]) || _expr[_pos] == '_'))
                _pos++;

            if (_pos == start)
                return false;

            string ident = _expr[start.._pos];
            return _defines.Contains(ident);
        }

        private bool Match(string op)
        {
            SkipWhitespace();
            if (_pos + op.Length <= _expr.Length && _expr.AsSpan(_pos, op.Length).SequenceEqual(op))
            {
                _pos += op.Length;
                return true;
            }

            return false;
        }

        private void SkipWhitespace()
        {
            while (_pos < _expr.Length && char.IsWhiteSpace(_expr[_pos]))
                _pos++;
        }
    }
}
