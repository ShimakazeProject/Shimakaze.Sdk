using DotMake.CommandLine;

using Shimakaze.Sdk.Ra2lyn.Analyzer.Common.Rules.Bundle;
using Shimakaze.Sdk.Ra2lyn.Rules.Compiler;

namespace Shimakaze.Sdk.Engine.Cli.Commands.Ra2lyn;

/// <summary>
/// 将 Standard v1 <c>INI Docs</c> 目录按引擎分别编译为 <c>{engine}.json</c>（如 <c>vanilla.json</c>、<c>ares.json</c>、<c>phobos.json</c>、<c>kratos.json</c>）。
/// </summary>
[CliCommand(Description = "将 INI Docs 按引擎分别编译为 {engine}.json 规则包", Name = "compile", Parent = typeof(RulesCommand))]
internal sealed class CompileRulesCommand
{
    /// <summary>
    /// INI Docs 根目录路径。
    /// </summary>
    [CliOption(Description = "INI Docs 根目录路径", Alias = "i")]
    public required DirectoryInfo Input { get; set; }

    /// <summary>
    /// 输出规则包的目录路径（按引擎生成 <c>{engine}.json</c>）。
    /// </summary>
    [CliOption(Description = "输出规则包的目录路径（生成 vanilla.json、ares.json 等）", Alias = "o")]
    public required DirectoryInfo Output { get; set; }

    /// <summary>
    /// 可选：输出文档索引的目录路径（按引擎生成 <c>{engine}.docs.json</c>）。
    /// </summary>
    [CliOption(Description = "可选：输出 LSP 文档索引的目录路径（生成 {engine}.docs.json）", Required = false)]
    public DirectoryInfo? DocsOutput { get; set; }

    /// <summary>
    /// 是否输出格式化缩进的 JSON。
    /// </summary>
    [CliOption(Description = "是否输出格式化缩进的 JSON", Required = false)]
    public bool Indented { get; set; }

    /// <summary>
    /// 执行规则编译并按引擎写出 JSON 产物。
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

        Output.Create();
        foreach ((string engineName, var bundle) in result.Bundles)
        {
            string outPath = Path.Combine(Output.FullName, $"{engineName}.json");
            await using FileStream stream = new(outPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await RuleBundleSerializer.SerializeAsync(stream, bundle, Indented);

            int keyCount = bundle.Groups.Values.Sum(static g =>
                g.Globals.Values.Sum(static s => s.Keys.Count + (s.PatternKeys?.Count ?? 0))
                + g.Sections.Values.Sum(static s => s.Keys.Count + (s.PatternKeys?.Count ?? 0)));

            Console.WriteLine(
                $"已生成 {engineName}.json（defines: {bundle.Defines.Count}, types: {bundle.Types.Count}, groups: {bundle.Groups.Count}, keys: {keyCount}）");
        }

        if (DocsOutput is not null)
        {
            DocsOutput.Create();
            foreach ((string engineName, var docs) in result.Docs)
            {
                string docsPath = Path.Combine(DocsOutput.FullName, $"{engineName}.docs.json");
                await using FileStream docsStream = new(docsPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                await RuleBundleSerializer.SerializeDocsAsync(docsStream, docs, Indented);
            }
        }

        return 0;
    }
}
