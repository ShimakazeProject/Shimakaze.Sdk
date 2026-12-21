using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;

/// <summary>
/// 规则包与文档索引包的 AOT 兼容 JSON 序列化上下文。
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(RuleBundle))]
[JsonSerializable(typeof(RuleDocsBundle))]
public sealed partial class RuleBundleJsonContext : JsonSerializerContext
{
}

/// <summary>
/// 规则包与文档索引包的 JSON 读写辅助类。
/// </summary>
public static class RuleBundleSerializer
{
    private static readonly RuleBundleJsonContext CompactContext = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    });

    private static readonly RuleBundleJsonContext IndentedContext = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    });

    /// <summary>
    /// 将 <see cref="RuleBundle"/> 序列化写入目标流。
    /// </summary>
    public static Task SerializeAsync(
        Stream stream,
        RuleBundle bundle,
        bool indented = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(bundle);

        var context = indented ? IndentedContext : CompactContext;
        return JsonSerializer.SerializeAsync(stream, bundle, context.RuleBundle, cancellationToken);
    }

    /// <summary>
    /// 将 <see cref="RuleDocsBundle"/> 序列化写入目标流。
    /// </summary>
    public static Task SerializeDocsAsync(
        Stream stream,
        RuleDocsBundle docs,
        bool indented = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(docs);

        var context = indented ? IndentedContext : CompactContext;
        return JsonSerializer.SerializeAsync(stream, docs, context.RuleDocsBundle, cancellationToken);
    }

    /// <summary>
    /// 从流反序列化 <see cref="RuleBundle"/>。
    /// </summary>
    public static ValueTask<RuleBundle?> DeserializeAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return JsonSerializer.DeserializeAsync(stream, CompactContext.RuleBundle, cancellationToken);
    }

    /// <summary>
    /// 从流反序列化 <see cref="RuleDocsBundle"/>。
    /// </summary>
    public static ValueTask<RuleDocsBundle?> DeserializeDocsAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return JsonSerializer.DeserializeAsync(stream, CompactContext.RuleDocsBundle, cancellationToken);
    }
}
