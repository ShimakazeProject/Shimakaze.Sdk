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
    public static void Write(TextWriter writer, CsfData value)
    {
        ArgumentNullException.ThrowIfNull(writer);

        var data = YamlNode.FromObject(value.Labels, CsfYamlV1YamlSerializerContext.Default.Options, typeof(List<CsfLabel>));

        PreferPlainKeysAndLiteralMultiline(data);

        writer.WriteLine($"# yaml-language-server: $schema={YamlConstants.SchemaUrls.V1.Head}");
        YamlSerializer.Serialize(writer, value.Metadata, CsfYamlV1YamlSerializerContext.Default.CsfMetadata);

        writer.WriteLine("---");
        writer.WriteLine($"# yaml-language-server: $schema={YamlConstants.SchemaUrls.V1.Data}");
        WriteLabels(writer, data);
    }

    /// <summary>
    /// 写入到文本流
    /// </summary>
    /// <param name="stream"></param>
    /// <param name="value"></param>
    public static void Write(Stream stream, CsfData value)
    {
        using StreamWriter writer = new(stream, leaveOpen: true);
        Write(writer, value);
    }

    private static void WriteLabels(TextWriter writer, YamlNode? node)
    {
        if (node is not YamlMapping mapping)
        {
            node?.WriteTo(writer, true);
            return;
        }

        foreach (var pair in mapping)
        {
            WriteScalarKey(writer, pair.Key);
            writer.Write(':');
            WriteNodeValue(writer, pair.Value, indent: 0);
        }
    }

    private static void WriteScalarKey(TextWriter writer, YamlNode key)
    {
        using StringWriter sw = new();
        key.WriteTo(sw, true);
        writer.Write(sw.ToString().TrimEnd('\r', '\n'));
    }

    private static void WriteNodeValue(TextWriter writer, YamlNode? value, int indent)
    {
        if (value is YamlValue scalar && scalar.Value is { } text && CanWriteAsLiteralBlock(text))
        {
            WriteLiteralBlock(writer, text, indent + 2);
            return;
        }

        if (value is YamlMapping mapping)
        {
            writer.WriteLine();
            string pad = new(' ', indent + 2);
            foreach (var pair in mapping)
            {
                writer.Write(pad);
                WriteScalarKey(writer, pair.Key);
                writer.Write(':');
                WriteNodeValue(writer, pair.Value, indent + 2);
            }
            return;
        }

        if (value is YamlSequence sequence)
        {
            writer.WriteLine();
            string pad = new(' ', indent + 2);
            foreach (var item in sequence)
            {
                writer.Write(pad);
                writer.Write('-');
                WriteNodeValue(writer, item, indent + 2);
            }
            return;
        }

        writer.Write(' ');
        if (value is not null)
        {
            using StringWriter sw = new();
            value.WriteTo(sw, true);
            writer.Write(sw.ToString().TrimEnd('\r', '\n'));
        }
        writer.WriteLine();
    }

    private static bool CanWriteAsLiteralBlock(string text)
    {
        if (!text.Contains('\n'))
            return false;

        foreach (char c in text)
        {
            if (c is '\n' or '\t')
                continue;

            if (c is < ' ' or '\x7f' or >= '\x80' and <= '\x9f' and not '\x85')
                return false;
        }

        return true;
    }

    private static void WriteLiteralBlock(TextWriter writer, string text, int indent)
    {
        string indicator;
        string body;
        if (text.EndsWith("\n\n", StringComparison.Ordinal))
        {
            indicator = "|+";
            body = text;
        }
        else if (text.EndsWith('\n'))
        {
            indicator = "|";
            body = text[..^1];
        }
        else
        {
            indicator = "|-";
            body = text;
        }

        writer.Write(' ');
        writer.WriteLine(indicator);

        string pad = new(' ', indent);
        string[] lines = body.Split('\n');
        foreach (string line in lines)
        {
            if (line.Length > 0)
            {
                writer.Write(pad);
                writer.Write(line);
            }
            writer.WriteLine();
        }
    }

    /// <summary>
    /// <see cref="YamlSerializer"/> 写 mapping key 时会强制加引号；
    /// Model 层按事件写出时，把键恢复成 plain 隐式即可得到无引号的键，
    /// 不安全的键仍会被 emitter 自动加引号。
    /// </summary>
    private static void PreferPlainKeysAndLiteralMultiline(YamlNode? node)
    {
        switch (node)
        {
            case YamlMapping mapping:
                foreach (var pair in mapping)
                {
                    if (pair.Key is YamlValue keyValue)
                    {
                        keyValue.Style = ScalarStyle.Any;
                        keyValue.IsPlainImplicit = true;
                    }

                    PreferPlainKeysAndLiteralMultiline(pair.Value);
                }

                break;

            case YamlSequence sequence:
                foreach (var item in sequence)
                    PreferPlainKeysAndLiteralMultiline(item);

                break;
        }
    }
}
