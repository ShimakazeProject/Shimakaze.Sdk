using System.Globalization;

using SharpYaml.Serialization;

namespace Shimakaze.Sdk.Csf.Yaml;

/// <summary>
/// Csf 元数据 Yaml 转换器
/// </summary>
public sealed class CsfMetadataYamlConverterV1 : YamlConverter<CsfMetadata>
{
    /// <inheritdoc/>
    public override CsfMetadata Read(YamlReader reader)
    {
        if (!reader.TryGetConverter<CsfLanguageYamlConverterV1>(out var languageConverter))
            languageConverter = new();

        CsfMetadata metadata = new();

        reader.Read();

        while (reader.TokenType is not YamlTokenType.EndMapping)
        {
            string key = reader.GetScalarValue();
            reader.Read();

            switch (key)
            {
                case "lang":
                    metadata.Language = languageConverter.Read(reader);
                    break;

                case "version":
                    metadata.Version = int.Parse(reader.GetScalarValue(), CultureInfo.InvariantCulture);
                    reader.Read();
                    break;

                default:
                    reader.Skip();
                    break;
            }
        }

        reader.Read();

        return metadata;
    }

    /// <inheritdoc/>
    public override void Write(YamlWriter writer, CsfMetadata value)
    {
        if (!writer.TryGetConverter<CsfLanguageYamlConverterV1>(out var languageConverter))
            languageConverter = new();

        writer.WriteStartMapping();

        writer.WritePropertyName("lang");
        languageConverter.Write(writer, value.Language);

        writer.WritePropertyName("version");
        writer.WriteScalar(value.Version);

        writer.WriteEndMapping();
    }
}
