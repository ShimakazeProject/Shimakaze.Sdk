using Shimakaze.Sdk.Ra2lyn.Common.Compilation;
using Shimakaze.Sdk.Ra2lyn.Common.Source;

namespace Shimakaze.Sdk.Ra2lyn.Common.Emit;

/// <summary>
/// 发射器契约：把 <see cref="CompilationModel"/> 转换为具体格式的产物。
/// </summary>
public interface IEmitter
{
    /// <summary>
    /// 执行发射；通过 <paramref name="createWriter"/> 按输出文件名创建 <see cref="TextWriter"/> 并写出产物。
    /// 不支持的选项（如保留注释）必须报错，禁止静默忽略。
    /// </summary>
    Task<EmitResult> EmitAsync(
        CompilationModel model,
        EmitOptions options,
        Func<string, TextWriter> createWriter,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// 发射选项。
/// </summary>
public sealed record class EmitOptions
{
    /// <summary>
    /// 是否丢弃不可达实体。
    /// </summary>
    public bool TreeShaking { get; init; }

    /// <summary>
    /// 是否保留注释；MVP 的 INI 发射器不支持该选项。
    /// </summary>
    public bool PreserveComments { get; init; }

    /// <summary>
    /// 输出使用的换行符。
    /// </summary>
    public string NewLine { get; init; } = "\r\n";

    /// <summary>
    /// 组名 → 输出文件名映射。未在映射中的组回退到 <c>{组名}.ini</c>。
    /// 例如 <c>{"rule": "rulesmd.ini"}</c> 表示 rule 组输出为 rulesmd.ini。
    /// </summary>
    public IReadOnlyDictionary<string, string> GroupOutputNames { get; init; }
        = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// 发射结果。
/// </summary>
/// <param name="Files">实际写出的文件名列表。</param>
/// <param name="Diagnostics">发射阶段产生的诊断。</param>
public sealed record class EmitResult(
    IReadOnlyList<string> Files,
    IReadOnlyList<Diagnostic> Diagnostics);
