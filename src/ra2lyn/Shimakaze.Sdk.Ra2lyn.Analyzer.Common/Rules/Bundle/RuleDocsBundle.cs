namespace Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;

/// <summary>
/// 可选的文档索引包（对应 <c>.ra2docs.json</c>），供 LSP 悬浮提示与补全说明使用。
/// </summary>
public sealed class RuleDocsBundle
{
    /// <summary>
    /// 规范版本号（当前为 <c>1</c>）。
    /// </summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>
    /// 类型与枚举文档集合。
    /// </summary>
    public Dictionary<string, List<RuleDocEntry>> Types { get; init; } = [];

    /// <summary>
    /// 节定义文档集合（键为规范节 ID 或全局节名）。
    /// </summary>
    public Dictionary<string, List<RuleDocEntry>> Sections { get; init; } = [];

    /// <summary>
    /// 键文档集合（键为 <c>{group}/{section}/{key}</c>）。
    /// </summary>
    public Dictionary<string, List<RuleDocEntry>> Keys { get; init; } = [];
}

/// <summary>
/// 单条文档索引项。
/// </summary>
public sealed class RuleDocEntry
{
    /// <summary>
    /// 首段纯文本摘要。
    /// </summary>
    public required string Summary { get; init; }

    /// <summary>
    /// 完整 Markdown 正文。
    /// </summary>
    public required string Markdown { get; init; }

    /// <summary>
    /// 官方文档外链。
    /// </summary>
    public string? DocsUrl { get; init; }

    /// <summary>
    /// 生效条件表达式。
    /// </summary>
    public string? When { get; init; }

    /// <summary>
    /// 层合并优先级序号。
    /// </summary>
    public int Order { get; init; }

    /// <summary>
    /// 文档来源相对路径。
    /// </summary>
    public required string Source { get; init; }
}
