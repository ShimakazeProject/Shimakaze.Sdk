using System.Diagnostics.CodeAnalysis;

using SharpYaml;
using SharpYaml.Serialization;

namespace Shimakaze.Sdk.Csf.Yaml;

internal static class YamlSerializerOptionsExtensions
{
    extension(YamlReaderWriterBase readerWriterBase)
    {
        public bool TryGetConverter<TConverter>([NotNullWhen(true)] out TConverter? converter)
            where TConverter : YamlConverter
            => readerWriterBase.Options.TryGetConverter(out converter);
    }

    extension(YamlSerializerOptions options)
    {
        public bool TryGetConverter<TConverter>([NotNullWhen(true)] out TConverter? converter)
            where TConverter : YamlConverter
        {
            converter = options.Converters.FirstOrDefault(i => i is TConverter) as TConverter;
            return converter is not null;
        }
    }
}
