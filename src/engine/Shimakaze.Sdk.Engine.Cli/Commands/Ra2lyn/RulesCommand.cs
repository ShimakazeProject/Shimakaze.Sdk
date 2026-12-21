using DotMake.CommandLine;

namespace Shimakaze.Sdk.Engine.Cli.Commands.Ra2lyn;

/// <summary>
/// Ra2lyn 规则工具子命令根节点。
/// </summary>
[CliCommand(Description = "Ra2lyn 规则编译与校验工具", Name = "rules", Parent = typeof(Ra2lynCommand))]
internal sealed class RulesCommand
{
}
