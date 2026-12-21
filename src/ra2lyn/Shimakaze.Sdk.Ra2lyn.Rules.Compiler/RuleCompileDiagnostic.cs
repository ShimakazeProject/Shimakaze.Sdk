using Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;

namespace Shimakaze.Sdk.Ra2lyn.Rules.Compiler;

/// <summary>
/// 规则编译诊断严重级别。
/// </summary>
public enum RuleCompileSeverity
{
    /// <summary>
    /// 警告（不阻止生成产物）。
    /// </summary>
    Warning,

    /// <summary>
    /// 错误（阻止生成产物或返回非零退出码）。
    /// </summary>
    Error,
}

/// <summary>
/// 规则编译阶段产生的一条诊断。
/// </summary>
/// <param name="Severity">严重级别。</param>
/// <param name="Code">诊断代码（如 <c>RUL001</c>）。</param>
/// <param name="Message">错误或警告描述。</param>
/// <param name="SourcePath">关联文档相对路径。</param>
public sealed record class RuleCompileDiagnostic(
    RuleCompileSeverity Severity,
    string Code,
    string Message,
    string? SourcePath = null);

/// <summary>
/// <see cref="IniDocsCompiler"/> 的编译结果。
/// </summary>
/// <param name="Bundle">编译生成的规则包。</param>
/// <param name="Docs">提取生成的文档索引包。</param>
/// <param name="Diagnostics">编译与静态自检产生的全部诊断。</param>
public sealed record class RuleCompileResult(
    RuleBundle Bundle,
    RuleDocsBundle Docs,
    IReadOnlyList<RuleCompileDiagnostic> Diagnostics)
{
    /// <summary>
    /// 是否存在错误级诊断。
    /// </summary>
    public bool HasErrors => Diagnostics.Any(static d => d.Severity is RuleCompileSeverity.Error);
}
