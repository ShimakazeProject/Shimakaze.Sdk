
using System.Buffers;
using System.Globalization;
using System.Text;

using DotMake.CommandLine;

using Shimakaze.Sdk.Engine.Cli.Resources;

namespace Shimakaze.Sdk.Engine.Cli.Commands.Csf;

[CliCommand(Description = nameof(Resource.Command_Csf_SafeYaml_Description), Parent = typeof(CsfCommand))]
internal sealed class SafeYamlCommand
{
    [CliOption(Description = nameof(Resource.Command_Csf_SafeYaml_Input_Description), Alias = "i")]
    public required FileInfo Input { get; set; }

    [CliOption(Description = nameof(Resource.Command_Csf_SafeYaml_Output_Description), Alias = "o", Required = false)]
    public FileInfo? Output { get; set; } = null;

    public async Task RunAsync()
    {
        Output ??= new(Path.ChangeExtension(Input.FullName, ".safe.yaml"));

        using var reader = Input.OpenText();
        await using var writer = Output.CreateText();

        char[] buffer = new char[2];

        while (true)
        {
            int first = reader.Read();

            if (first < 0)
                break;

            buffer[0] = (char)first;

            var status = Rune.DecodeFromUtf16(
                buffer.AsSpan(0, 1),
                out var rune,
                out int charsConsumed);

            if (char.IsHighSurrogate(buffer[0]))
            {
                int second = reader.Read();

                if (second < 0 || !char.IsLowSurrogate((char)second))
                    throw new InvalidDataException("Input contains an invalid UTF-16 surrogate pair.");

                buffer[1] = (char)second;

                status = Rune.DecodeFromUtf16(
                    buffer,
                    out rune,
                    out charsConsumed);
            }
            else if (status != OperationStatus.Done)
            {
                throw new InvalidDataException("Input contains invalid UTF-16 data.");
            }

            if (IsPrintable(rune))
            {
                writer.Write(rune.ToString());
                continue;
            }

            int scalar = rune.Value;
            int digits = scalar <= 0xFF ? 2 :
                scalar <= 0xFFFF ? 4 : 8;

            string format = digits switch
            {
                2 => "\\x",
                4 => "\\u",
                _ => "\\U"
            };

            await writer.WriteAsync(format);
            await writer.WriteAsync(scalar.ToString($"X{digits}", CultureInfo.InvariantCulture));
        }
    }

    private static bool IsPrintable(Rune rune)
        => rune.Value is 0x09 or 0x0A or 0x0D or 0x85
            or >= 0x20 and <= 0x7E
            or >= 0xA0 and <= 0xD7FF
            or >= 0xE000 and <= 0xFFFD
            or >= 0x10000 and <= 0x10FFFF;
}
