using System.ComponentModel.DataAnnotations;
using System.Text.Encodings.Web;
using System.Text.Json;
using Alba.Build.Logging.Cli;
using ConsoleAppFramework;

[assembly: ConsoleAppFrameworkGeneratorOptions(
    DisableNamingConversion = false
)]

ConsoleApp.Log = Out.WriteLine;
ConsoleApp.LogError = Error.WriteLine;
ConsoleApp.JsonSerializerOptions = new() {
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    DictionaryKeyPolicy = JsonNamingPolicy.KebabCaseLower,
    PropertyNamingPolicy = JsonNamingPolicy.KebabCaseLower,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowDuplicateProperties = false,
    AllowTrailingCommas = true,
    PropertyNameCaseInsensitive = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    WriteIndented = true,
};
await ConsoleApp.Create().RunAsync(args);

[RegisterCommands]
[ConsoleAppFilter<ConsoleAppGeneralFilter>]
internal class AppCommands
{
    //[Command("")]
    //public void Root() => WriteLine("Root");

    // TODO: <param name="gitDir">Path to directory for .git indexes (Default: .git subdirectory)</param>
    /// <summary>Generate SARIF file based on documentation for the specified error code prefix.</summary>
    /// <param name="prefix">Error code prefix (Values: NETSDK, MSB, NU)</param>
    /// <param name="workDir">Path to repositories directory</param>
    /// <param name="outDir">Path to output directory for SARIF files</param>
    public void GenerateSarif(
        [Argument, EnumDataType(typeof(ErrorCodePrefix))] ErrorCodePrefix prefix,
        [Required, ValidPath(IsDirectory = true, IsAccessible = true)] string workDir = "./git",
        //[ValidPath(IsDirectory = true, IsAccessible = true)] string? gitDir = null,
        [Required, ValidPath(IsDirectory = true, IsAccessible = true)] string outDir = "."
    )
    {
        SarifGenerator.Generators[prefix].GenerateSarif(workDir, outDir);
    }
}