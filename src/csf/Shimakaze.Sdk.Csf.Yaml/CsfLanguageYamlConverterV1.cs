using System.Globalization;

using SharpYaml.Serialization;

namespace Shimakaze.Sdk.Csf.Yaml;

/// <summary>
/// Csf 语言 Yaml 转换器
/// </summary>
public sealed class CsfLanguageYamlConverterV1 : YamlConverter<CsfLanguage>
{
    /// <inheritdoc/>
    public override CsfLanguage Read(YamlReader reader)
    {
        string value = reader.GetScalarValue();
        reader.Read();

        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int language)
            ? language
            : CsfLanguage.Parse(value);
    }

    /// <inheritdoc/>
    public override void Write(YamlWriter writer, CsfLanguage value)
    {
        if (value.Value is >= 0 and <= 9)
            writer.WriteString(value.ToString());
        else
            writer.WriteScalar(value.Value);
    }
}
