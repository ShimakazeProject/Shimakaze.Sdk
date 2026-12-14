using SharpYaml;
using SharpYaml.Model;

namespace Shimakaze.Sdk.Csf.Yaml;

/// <summary>
/// CSF YAML Deserializer.
/// </summary>
public static class CsfYamlV1Reader
{
    /// <summary>
    /// 从文本流读取 CSF 数据
    /// </summary>
    /// <param name="reader"></param>
    /// <returns></returns>
    public static CsfData Read(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var stream = YamlStream.Load(reader);

        if (stream.Count < 2)
        {
            throw new YamlException(
                Mark.Empty,
                Mark.Empty,
                "CSF YAML must contain a head document and a data document.");
        }

        var headNode = stream[0].Contents
            ?? throw new YamlException(Mark.Empty, Mark.Empty, "CSF YAML head document is empty.");
        var dataNode = stream[1].Contents
            ?? throw new YamlException(Mark.Empty, Mark.Empty, "CSF YAML data document is empty.");

        var metadata = headNode.ToObject<CsfMetadata>(CsfYamlV1YamlSerializerContext.Default.Options);
        var labels = dataNode.ToObject<List<CsfLabel>>(CsfYamlV1YamlSerializerContext.Default.Options) ?? [];

        var result = new CsfData(metadata, labels);
        result.UpdateMetadataCount();

        return result;
    }

    /// <summary>
    /// 从文本流读取 CSF 数据
    /// </summary>
    /// <param name="stream"></param>
    /// <returns></returns>
    public static CsfData Read(Stream stream)
    {
        using StreamReader reader = new(stream, leaveOpen: true);
        return Read(reader);
    }
}
