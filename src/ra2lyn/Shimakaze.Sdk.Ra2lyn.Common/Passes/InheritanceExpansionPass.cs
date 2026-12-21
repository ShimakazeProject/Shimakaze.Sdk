using Shimakaze.Sdk.Ra2lyn.Common.Compilation;
using Shimakaze.Sdk.Ra2lyn.Common.Ir;

namespace Shimakaze.Sdk.Ra2lyn.Common.Passes;

/// <summary>
/// 继承展开 Pass：将 <c>[Child]:[Base1],[Base2]</c> 中父节的属性按顺序合入子节（子节自身属性优先）。
/// </summary>
public sealed class InheritanceExpansionPass : ICompilationPass
{
    /// <inheritdoc/>
    public string Name => "InheritanceExpansion";

    /// <inheritdoc/>
    public void Run(CompilationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Entities.Count is 0)
            return;

        Dictionary<(string Group, string Name), EntityModel> byKey = [];
        foreach (var entity in context.Entities)
            byKey[(entity.Group, entity.Name)] = entity;

        Dictionary<(string Group, string Name), List<PropertyModel>> resolvedCache = [];
        HashSet<(string Group, string Name)> visiting = [];

        List<EntityModel> updated = [.. context.Entities];
        bool changed = false;

        for (int i = 0; i < updated.Count; i++)
        {
            var entity = updated[i];
            if (entity.BaseNames.Count is 0)
                continue;

            List<PropertyModel> expanded = ResolveProperties(entity, byKey, resolvedCache, visiting);
            updated[i] = new EntityModel
            {
                Id = entity.Id,
                Group = entity.Group,
                Name = entity.Name,
                BaseNames = [],
                Properties = expanded,
                Priority = entity.Priority,
                Origin = entity.Origin,
                IsTemplate = entity.IsTemplate,
            };
            changed = true;
        }

        if (changed)
            context.SetEntities(updated);
    }

    private static List<PropertyModel> ResolveProperties(
        EntityModel entity,
        Dictionary<(string Group, string Name), EntityModel> byKey,
        Dictionary<(string Group, string Name), List<PropertyModel>> cache,
        HashSet<(string Group, string Name)> visiting)
    {
        var key = (entity.Group, entity.Name);
        if (cache.TryGetValue(key, out var cached))
            return cached;

        if (!visiting.Add(key))
            return [.. entity.Properties];

        Dictionary<string, int> keyIndex = [with(StringComparer.OrdinalIgnoreCase)];
        List<PropertyModel> result = [];

        foreach (string baseName in entity.BaseNames)
        {
            if (!byKey.TryGetValue((entity.Group, baseName), out var baseEntity))
                continue;

            foreach (var prop in ResolveProperties(baseEntity, byKey, cache, visiting))
            {
                if (keyIndex.TryGetValue(prop.Key, out int idx))
                {
                    result[idx] = prop;
                }
                else
                {
                    keyIndex[prop.Key] = result.Count;
                    result.Add(prop);
                }
            }
        }

        foreach (var prop in entity.Properties)
        {
            if (keyIndex.TryGetValue(prop.Key, out int idx))
            {
                result[idx] = prop;
            }
            else
            {
                keyIndex[prop.Key] = result.Count;
                result.Add(prop);
            }
        }

        visiting.Remove(key);
        cache[key] = result;
        return result;
    }
}
