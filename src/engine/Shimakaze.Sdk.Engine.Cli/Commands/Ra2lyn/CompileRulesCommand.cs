using DotMake.CommandLine;

using Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;
using Shimakaze.Sdk.Ra2lyn.Rules.Compiler;

namespace Shimakaze.Sdk.Engine.Cli.Commands.Ra2lyn;

/// <summary>
/// 将 Standard v1 <c>INI Docs</c> 目录编译为 <c>.ra2rules.json</c>（及可选的 <c>.ra2docs.json</c>）。
/// </summary>
[CliCommand(Description = "将 INI Docs 仓库编译为 .ra2rules.json 规则包", Name = "compile", Parent = typeof(RulesCommand))]
internal sealed class CompileRulesCommand
{
    /// <summary>
    /// INI Docs 根目录路径。
    /// </summary>
    [CliOption(Description = "INI Docs 根目录路径", Alias = "i")]
    public required DirectoryInfo Input { get; set; }

    /// <summary>
    /// 输出的规则包 JSON 文件路径（如 <c>ra2rules.json</c>）。
    /// </summary>
    [CliOption(Description = "输出的规则包 JSON 文件路径", Alias = "o")]
    public required FileInfo Output { get; set; }

    /// <summary>
    /// 可选：输出的文档索引 JSON 文件路径（如 <c>ra2docs.json</c>）。
    /// </summary>
    [CliOption(Description = "可选：输出的 LSP 文档索引 JSON 文件路径", Required = false)]
    public FileInfo? DocsOutput { get; set; }

    /// <summary>
    /// 是否输出格式化缩进的 JSON。
    /// </summary>
    [CliOption(Description = "是否输出格式化缩进的 JSON", Required = false)]
    public bool Indented { get; set; }

    /// <summary>
    /// 执行规则编译并写出 JSON 产物。
    /// </summary>
    public async Task<int> RunAsync()
    {
        var result = await IniDocsCompiler.CompileAsync(Input);

        foreach (var diagnostic in result.Diagnostics)
        {
            string location = diagnostic.SourcePath is { Length: > 0 } path ? $"{path}: " : string.Empty;
            Console.WriteLine($"{location}{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
        }

        if (result.HasErrors)
            return 1;

        Output.Directory?.Create();
        await using (FileStream stream = new(Output.FullName, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            await RuleBundleSerializer.SerializeAsync(stream, result.Bundle, Indented);

        if (DocsOutput is not null)
        {
            DocsOutput.Directory?.Create();
            await using FileStream docsStream = new(DocsOutput.FullName, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await RuleBundleSerializer.SerializeDocsAsync(docsStream, result.Docs, Indented);
        }

        int keyCount = result.Bundle.Groups.Values.Sum(static g =>
            g.Globals.Values.Sum(static s => s.Keys.Count + (s.PatternKeys?.Count ?? 0))
            + g.Sections.Values.Sum(static s => s.Keys.Count + (s.PatternKeys?.Count ?? 0)));

        Console.WriteLine(
            $"已生成规则包: {Output.FullName}（defines: {result.Bundle.Defines.Count}, types: {result.Bundle.Types.Count}, groups: {result.Bundle.Groups.Count}, keys: {keyCount}）");

        return 0;
    }
}
