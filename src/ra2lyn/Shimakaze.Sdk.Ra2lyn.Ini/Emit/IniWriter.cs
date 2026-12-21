using Shimakaze.Sdk.Ra2lyn.Common.Compilation;
using Shimakaze.Sdk.Ra2lyn.Common.Emit;
using Shimakaze.Sdk.Ra2lyn.Common.Ir;

namespace Shimakaze.Sdk.Ra2lyn.Ini.Emit;

/// <summary>
/// INI 发射器：把 <see cref="CompilationModel"/> 按组/文档顺序流式写回 INI 文本。
/// </summary>
/// <remarks>
/// <para>
/// 输出语法固定为：<c>[Name]</c>、随后每行一个 <c>Key=Value</c>；
/// 每节之后输出一个空行（即两节之间恰好一个空行）。
/// </para>
/// <para>
/// 多文档：按实体所属规则组分文件，文件名为 <c>{组名}.ini</c>（组名为空时使用 <c>output.ini</c>）。
/// </para>
/// <para>
/// 注释不保留；MVP 不支持 <see cref="EmitOptions.PreserveComments"/>，传入 <see langword="true"/> 时抛
/// <see cref="NotSupportedException"/>，禁止静默忽略。
/// </para>
/// </remarks>
public sealed class IniWriter : IEmitter
{
    /// <inheritdoc/>
    public async Task<EmitResult> EmitAsync(
        CompilationModel model,
        EmitOptions options,
        Func<string, TextWriter> createWriter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(createWriter);

        if (options.PreserveComments)
            throw new NotSupportedException("INI 发射器暂不支持保留注释");

        string newLine = options.NewLine;
        Dictionary<string, List<EntityModel>> groupedFiles = [with(StringComparer.OrdinalIgnoreCase)];

        // TreeShaking 只依据分析阶段给出的可达集合；没有可达集合时不做裁剪。
        HashSet<EntityId>? reachable = options.TreeShaking && model.ReachableEntities is { } set
            ? [.. set]
            : null;

        foreach (var entity in model.Entities)
        {
            if (reachable is not null && !reachable.Contains(entity.Id))
                continue;

            string fileName = GetFileName(entity.Group, options.GroupOutputNames);
            if (!groupedFiles.TryGetValue(fileName, out var entities))
            {
                entities = [];
                groupedFiles[fileName] = entities;
            }

            entities.Add(entity);
        }

        // 输出的文件顺序即首次登记顺序：按组逐文件创建 TextWriter 流式写出。
        List<string> writtenFiles = [with(groupedFiles.Count)];
        foreach ((string fileName, var entities) in groupedFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using TextWriter writer = createWriter(fileName);
            foreach (var entity in entities)
                await WriteEntityAsync(writer, entity, newLine, cancellationToken);

            await writer.FlushAsync(cancellationToken);
            writtenFiles.Add(fileName);
        }

        return new EmitResult(writtenFiles, []);
    }

    /// <summary>
    /// 按规则组取输出文件名；优先查 <paramref name="groupOutputNames"/>，未命中时回退到 <c>{组名}.ini</c>；
    /// 组名为空时使用固定文件名 <c>output.ini</c>。
    /// </summary>
    private static string GetFileName(string group, IReadOnlyDictionary<string, string> groupOutputNames)
    {
        return string.IsNullOrEmpty(group) ? "output.ini" : groupOutputNames.TryGetValue(group, out var name) ? name : $"{group}.ini";
    }

    /// <summary>
    /// 写出一个实体：节头与键值，末尾补一个空行。
    /// </summary>
    private static async Task WriteEntityAsync(
        TextWriter writer,
        EntityModel entity,
        string newLine,
        CancellationToken cancellationToken)
    {
        await writer.WriteAsync('[');
        await writer.WriteAsync(entity.Name.AsMemory(), cancellationToken);
        await writer.WriteAsync(']');
        await writer.WriteAsync(newLine.AsMemory(), cancellationToken);

        foreach (var property in entity.Properties)
        {
            await writer.WriteAsync(property.Key.AsMemory(), cancellationToken);
            await writer.WriteAsync('=');
            await writer.WriteAsync(property.Value.AsMemory(), cancellationToken);
            await writer.WriteAsync(newLine.AsMemory(), cancellationToken);
        }

        await writer.WriteAsync(newLine.AsMemory(), cancellationToken);
    }
}
