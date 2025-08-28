using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.CodeAnalysis.Sarif;
using Newtonsoft.Json;
using Opt = Alba.Build.Logging.SarifLoggerOptions;

namespace Alba.Build.Logging;

// dotnet build --no-restore "-logger:SarifLogger,Artifacts\debug_net6.0\Alba.Build.Logging.dll;filename=msbuild-log-2.sarif;flags=Default,IncludeMessageHigh,PrettyPrint"

public partial class SarifLogger : ILogger
{
    private const int MaxMessageLength = 128;

    [GeneratedRegex("""
        (?nx)
        \A
        ((
            (?<Text> [^\(]+ )
            \s
            \( (?<Url> http [^\)]+ ) \)
        ) | (
            (?<Text> .+ )
            , \s
            (?<Url> http .+ )
        ) | (
            (?<Text> .+ )
            \s See :? \s
            (?<Url> http .+ )
        ))
        \z
        """)]
    private static partial Regex ReMessageWithLink { get; }

    private Dictionary<string, string> _params = new(StringComparer.OrdinalIgnoreCase);
    private Opt _options = Opt.Default;
    private string _fileName = "msbuild.sarif";

    private readonly List<BuildMessage> _messages = [ ];
    private readonly List<Artifact> _artifacts = [ ];
    private readonly List<ReportingDescriptor> _rules = [ ];
    private readonly List<Result> _results = [ ];
    private readonly HashSet<Artifact> _artifactsSet = new(ArtifactLocationComparer.Instance);
    private readonly HashSet<ReportingDescriptor> _rulesSet = new(ReportingDescriptorIdComparer.Instance);
    private readonly HashSet<Result> _resultsSet = new(Result.ValueComparer);

    private Version BuildAssemblyVersion { get; set; } = new();

    public LoggerVerbosity Verbosity { get; set; }

    public string? Parameters { get; set; }

    public void Initialize(IEventSource eventSource)
    {
        // Verify that JSON is functional
        new JsonSerializer().Serialize(TextWriter.Null, new SarifLog());

        BuildAssemblyVersion = eventSource.GetType().Assembly.GetName().Version!;
        if (Parameters != null) {
            _params = Parameters.Split([ ';' ], StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Split([ '=' ], 2))
                .ToDictionary(p => p[0], p => p.ElementAtOrDefault(1) ?? "");

            _fileName = _params.GetValueOrDefault("filename") ?? "msbuild.sarif";
            var flagsStr = _params.GetValueOrDefault("flags") ?? $"{Opt.Default}";
            Enum.TryParse(flagsStr, true, out _options);
        }
        eventSource.AnyEventRaised += EventSource_AnyEventRaised;
    }

    private void EventSource_AnyEventRaised(object sender, BuildEventArgs e)
    {
        BuildMessage? message = e switch {
            CriticalBuildMessageEventArgs a =>
                HasOption(Opt.IncludeInfo) ? new(a) : null,
            BuildWarningEventArgs a =>
                HasOption(Opt.IncludeWarning) ? new(a) : null,
            BuildErrorEventArgs a =>
                HasOption(Opt.IncludeError) ? new(a) : null,
            BuildMessageEventArgs a =>
                HasOption(Opt.IncludeMessageLow | Opt.IncludeMessageNormal | Opt.IncludeMessageHigh) ?
                    a.Importance switch {
                        MessageImportance.Low =>
                            HasOption(Opt.IncludeMessageLow) ? new(a) : null,
                        MessageImportance.Normal =>
                            HasOption(Opt.IncludeMessageNormal) ? new(a) : null,
                        MessageImportance.High =>
                            HasOption(Opt.IncludeMessageHigh) ? new(a) : null,
                        _ => null,
                    } : null,
            _ => null,
        };
        if (message != null)
            _messages.Add(message);
    }

    private void AddResult(BuildMessage e)
    {
        if (e.Code?.IsEmpty != false)
            return;

        //Console.WriteLine(JsonConvert.SerializeObject(e, Formatting.Indented));
        var messageFull = e.Message ?? "";
        var messageLinkMatch = messageFull.ReMatch(ReMessageWithLink);
        var messageUrl = messageLinkMatch?.Chain(o => new Uri(o.Value("Url")));
        var messageFullWithoutLink = messageLinkMatch?.Value("Text") ?? messageFull;
        var messageFirstLine = messageFullWithoutLink.Split([ '\r', '\n' ], 2)[0];
        if (messageFirstLine.Length > MaxMessageLength)
            messageFirstLine = $"{messageFirstLine[..MaxMessageLength]}...";

        var helpLinkUrl = e.HelpLink?.Chain(s => new Uri(s));
        var helpKeywordUrl = e.HelpKeyword?.Chain(s => new Uri($"https://go.microsoft.com/fwlink/?LinkId={s}"));
        var hasUrl = (messageUrl ?? helpLinkUrl ?? helpKeywordUrl) != null;
        var helpText = new[] {
            messageFullWithoutLink,
            "",
            hasUrl ? "### See:" : null,
            hasUrl ? "" : null,
            messageUrl?.Chain(o => $"* [Details ({o.Host})]({o})"),
            helpLinkUrl?.Chain(o => $"* [Help ({o.Host})]({o})"),
            helpKeywordUrl?.Chain(o => $"* [Error code ({o.Host})]({o})"),
        }.Where(s => s != null).JoinString("\n").Trim();

        var fileUrl = e.File?.Chain(s => new Uri(s, UriKind.RelativeOrAbsolute));
        var ruleId = e.Code ?? e.Level.ToString().ToUpperInvariant() + "0000";
        if (e.Subcategory?.IsEmpty == false)
            ruleId = $"{e.Subcategory}/{ruleId}";

        if (fileUrl != null) {
            _artifactsSet.Add(new() {
                Location = new() {
                    Uri = fileUrl,
                },
                Roles = ArtifactRoles.AnalysisTarget,
            });
        }
        _rulesSet.Add(new() {
            Id = ruleId,
            Help = new() {
                Text = helpText,
                Markdown = helpText,
            },
            HelpUri = helpLinkUrl ?? messageUrl ?? helpKeywordUrl,
            NewTags = [ "MSBuild", e.SenderName ],
        });
        _resultsSet.Add(new() {
            Level = e.Level,
            RuleId = ruleId,
            RuleIndex = 0,
            OccurrenceCount = 1,
            Message = new() {
                Text = messageFirstLine,
            },
            Locations = [
                new() {
                    PhysicalLocation = new() {
                        ArtifactLocation = fileUrl != null ? new ArtifactLocation {
                            Uri = fileUrl,
                        } : null,
                        Region = e.LineNumber != 0 ? new Region {
                            StartLine = e.LineNumber,
                            EndLine = e.EndLineNumber,
                            StartColumn = e.ColumnNumber,
                            EndColumn = e.EndColumnNumber,
                        } : null,
                    },
                },
            ],
            Provenance = new() {
                LastDetectionTimeUtc = e.Timestamp.ToUniversalTime(),
            },
            NewTags = [ "MSBuild", e.SenderName ],
        });
    }

    public void Shutdown()
    {
        _messages.Sort(BuildMessage.Comparer);

        var thisAssemblyName = GetType().Assembly.GetName();
        var log = new SarifLog {
            SchemaUri = new("https://docs.oasis-open.org/sarif/sarif/v2.1.0/errata01/os/schemas/sarif-schema-2.1.0.json"),
            Version = SarifVersion.Current,
            Runs = [
                new() {
                    ColumnKind = ColumnKind.Utf16CodeUnits,
                    Tool = new() {
                        Driver = new() {
                            Name = "MSBuild",
                            Version = BuildAssemblyVersion.ToString(),
                            InformationUri = new("https://learn.microsoft.com/visualstudio/msbuild/"),
                            Rules = _rules,
                        },
                    },
                    Conversion = new() {
                        Tool = new() {
                            Driver = new() {
                                Name = GetType().Name,
                                Version = thisAssemblyName.Version!.ToString(),
                                Product = thisAssemblyName.Name,
                            },
                        },
                        Invocation = new() {
                            Arguments = (Parameters ?? "").Split([ ';' ], StringSplitOptions.RemoveEmptyEntries),
                        },
                    },
                    Artifacts = _artifacts,
                    Results = _results,
                },
            ],
        };
        log.SaveToJsonFile(_fileName, HasOption(Opt.PrettyPrint) ? Formatting.Indented : Formatting.None);
        //log.Save(sarifFilePath: fileName);
    }

    private bool HasOption(Opt option) => (_options & option) != 0;
}