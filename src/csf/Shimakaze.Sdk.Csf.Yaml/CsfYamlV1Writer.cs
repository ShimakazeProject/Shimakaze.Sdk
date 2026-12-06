using SharpYaml;
using SharpYaml.Model;

namespace Shimakaze.Sdk.Csf.Yaml;

/// <summary>
/// CSF YAML Serializer.
/// </summary>
public static class CsfYamlV1Writer
{
    /// <summary>
    /// 写入到文本流
    /// </summary>
    /// <param name="writer"></param>
    /// <param name="value"></param>
    /// <param name="options"></param>
    public static void Write(TextWriter writer, CsfData value, YamlSerializerOptions? options = default)
    {
        ArgumentNullException.ThrowIfNull(writer);
        options ??= CsfYamlV1Defaults.Options;

        var data = YamlNode.FromObject(value.Labels, options, typeof(List<CsfLabel>));

        PreferPlainKeys(data);

        writer.Write($"# yaml-language-server: $schema={YamlConstants.SchemaUrls.V1.Head}\n");
        YamlSerializer.Serialize(writer, value.Metadata, options);

        writer.Write("---\n");
        writer.Write($"# yaml-language-server: $schema={YamlConstants.SchemaUrls.V1.Data}\n");
        data.WriteTo(writer, true);
    }

    /// <summary>
    /// 写入到文本流
    /// </summary>
    /// <param name="stream"></param>
    /// <param name="value"></param>
    /// <param name="options"></param>
    public static void Write(Stream stream, CsfData value, YamlSerializerOptions? options = default)
    {
        using StreamWriter writer = new(stream, leaveOpen: true);
        Write(writer, value, options);
    }

    /// <summary>
    /// <see cref="YamlSerializer"/> 写 mapping key 时会强制加引号；
    /// Model 层按事件写出时，把键恢复成 plain 隐式即可得到无引号的键，
    /// 不安全的键仍会被 emitter 自动加引号。
    /// </summary>
    private static void PreferPlainKeys(YamlNode? node)
    {
        if (node is not YamlMapping mapping)
            return;

        foreach (var key in mapping.Keys)
        {
            if (key is not YamlValue keyValue)
                continue;

            keyValue.Style = ScalarStyle.Any;
            keyValue.IsPlainImplicit = true;
        }
    }
}
