using System.Diagnostics.CodeAnalysis;
using LibGit2Sharp;
using LibGit2Sharp.Handlers;
using Markdig;
using Markdig.Extensions.Yaml;
using Markdig.Renderers.Roundtrip;
using Markdig.Syntax;
using Microsoft.CodeAnalysis.Sarif;
using Newtonsoft.Json;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization.NamingConventions;

namespace Alba.Build.Logging.Cli;

internal abstract class SarifGenerator
{
    public static Dictionary<ErrorCodePrefix, SarifGenerator> Generators { get; } = new SarifGenerator[] {
        new BuildSarifGenerator(), new NetSdkSarifGenerator(), new NuGetSarifGenerator(),
    }.ToDictionary(g => g.Prefix);

    private bool _hasProgress;

    public abstract ErrorCodePrefix Prefix { get; }
    public abstract Uri GitRepository { get; }
    public abstract string DocsDirectory { get; }
    public virtual string BranchName => "main";
    private string RemoteName => "origin";

    [field: MaybeNull]
    protected IYamlDeserializer YamlDeserializer => field ??=
        new YamlDeserializerBuilder()
            .WithCaseInsensitivePropertyMatching()
            .WithNamingConvention(UnderscoredNamingConvention.Instance)
            .Build();

    [field: MaybeNull]
    protected MarkdownPipeline MarkdownPipeline => field ??=
        new MarkdownPipelineBuilder()
            .EnableTrackTrivia()
            .UseAutoLinks(new() { UseHttpsForWWWLinks = true })
            //.UseGridTables()
            .UsePipeTables(new() { RequireHeaderSeparator = true })
            .UseYamlFrontMatter()
            .Build();

    public void GenerateSarif(string workDir, string outDir)
    {
        CheckoutGitRepository(workDir);

        var docsDir = Path.Join(workDir, GitRepository.AbsolutePath, DocsDirectory);
        WriteLine($"Generating SARIF for {Prefix}...");
        var sarif = DocsToSarif(docsDir, outDir);

        var outPath = Path.GetFullPath(Path.Join(outDir, $"{$"{Prefix}".ToLowerInvariant()}.sarif"));
        WriteLine($"Saving SARIF for {Prefix} to {outPath}...");
        sarif.SaveToJsonFile(outPath, Formatting.Indented);
    }

    protected abstract SarifLog DocsToSarif(string docsDir, string outDir);

    private void CheckoutGitRepository(string workDir)
    {
        var source = $"{GitRepository}";
        var repoDir = Path.GetFullPath(Path.Join(workDir, GitRepository.AbsolutePath));
        //var gitDir = gitDirOverride != null
        //    ? Path.GetFullPath(Path.Join(gitDirOverride, GitRepository.AbsolutePath, ".git"))
        //    : Path.Join(repoDir, ".git");

        var fetchOptions = new FetchOptions {
            Depth = 1,
            TagFetchMode = TagFetchMode.None,
            OnProgress = OnProgress("fetch"),
            OnTransferProgress = OnTransferProgress("fetch"),
            OnUpdateTips = OnUpdateTips("fetch"),
        };
        var checkoutOptions = new CheckoutOptions {
            CheckoutModifiers = CheckoutModifiers.Force,
            OnCheckoutProgress = OnCheckoutProgress("checkout"),
        };
        var mergeOptions = new MergeOptions {
            FastForwardStrategy = FastForwardStrategy.FastForwardOnly,
            FileConflictStrategy = CheckoutFileConflictStrategy.Theirs,
            MergeFileFavor = MergeFileFavor.Theirs,
            OnCheckoutProgress = OnCheckoutProgress("merge: checkout"),
        };

        if (!Directory.Exists(repoDir)) {
            WithProgress($"Checking out {source} branch {BranchName} to {repoDir}...", () => {
                //Directory.CreateDirectory(repoDir);
                //Directory.CreateDirectory(gitDir);
                Repository.Clone(source, repoDir, new(fetchOptions) {
                    BranchName = BranchName,
                    Checkout = false,
                    OnCheckoutProgress = OnCheckoutProgress("checkout"),
                });

                //Repository.Init(repoDir, gitDir);
                //using var repo = new Repository(gitDir, new() {
                //    WorkingDirectoryPath = repoDir,
                //});
                //repo.Network.Remotes.Add(RemoteName, source);
                //Commands.Fetch(repo, RemoteName, [ ], fetchOptions, null);

                using var repo = new Repository(repoDir);
                repo.CheckoutPaths(RemoteName, [ DocsDirectory ], checkoutOptions);
            });
        }
        else {
            WithProgress($"Pulling updates from {source} branch {BranchName} to {repoDir}...", () => {
                //Commands.Pull(repo, signature, new() {
                //    FetchOptions = fetchOptions,
                //    MergeOptions = mergeOptions,
                //});

                using var repo = new Repository(repoDir);
                Commands.Fetch(repo, repo.Head.RemoteName, [ ], fetchOptions, null);
                repo.CheckoutPaths(repo.Head.RemoteName, [ DocsDirectory ], checkoutOptions);
            });
        }

        ProgressHandler OnProgress(string op) =>
            output => WriteProgress($"Git: {op}: progress: {output}");
        CheckoutProgressHandler OnCheckoutProgress(string op) =>
            (path, steps, totalSteps) => WriteProgress($"Git: {op}: {path} [{steps}/{totalSteps}]");
        TransferProgressHandler OnTransferProgress(string op) =>
            p => WriteProgress($"Git: {op}: transfer: {p.ReceivedObjects} / {p.TotalObjects} objects ({p.ReceivedBytes:N} bytes)");
        UpdateTipsHandler OnUpdateTips(string op) =>
            (name, id, newId) => WriteLineProgress($"Git: {op}: {name} {id.Sha[..8]} => {newId.Sha[..8]}");
    }

    private void WithProgress(string op, Action act)
    {
        _hasProgress = false;
        WriteLine(op);
        act();
        if (_hasProgress)
            WriteLine();
    }

    private bool WriteProgress(string s)
    {
        _hasProgress = true;
        SetCursorPosition(0, GetCursorPosition().Top);
        var maxLength = BufferWidth - 1;
        Write(s.Length > maxLength ? s[..(maxLength - 3)] + "..." : s.PadRight(maxLength));
        return true;
    }

    private bool WriteLineProgress(string s)
    {
        if (_hasProgress)
            WriteLine();
        _hasProgress = false;
        WriteLine(s);
        return true;
    }

    protected YamlNode ParseYaml(string str)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(str));
        return stream.Documents.Single(d => !d.RootNode.Equals(new YamlScalarNode(""))).RootNode;
    }

    protected MarkdownDocument ParseMarkdown(string str)
    {
        return Markdown.Parse(str, MarkdownPipeline);
    }

    protected (MarkdownDocument, YamlNode?) ParseMarkdownWithYaml(string str)
    {
        var md = ParseMarkdown(str);
        var yaml = md.Descendants<YamlFrontMatterBlock>().FirstOrDefault()
            ?.Chain(o => ParseYaml(str[o.Range]));
        return (md, yaml);
    }

    protected string GenerateMarkdown(MarkdownDocument md)
    {
        using var mdWriter = new StringWriter();
        var mdRenderer = new RoundtripRenderer(mdWriter);
        MarkdownPipeline.Setup(mdRenderer);
        mdRenderer.Render(md);
        mdWriter.Flush();
        return mdWriter.ToString().Trim();
    }
}

internal class BuildSarifGenerator : SarifGenerator
{
    public override ErrorCodePrefix Prefix => ErrorCodePrefix.MSB;
    public override Uri GitRepository => new("https://github.com/MicrosoftDocs/visualstudio-docs");
    public override string DocsDirectory => "docs/msbuild/errors";

    protected override SarifLog DocsToSarif(string docsDir, string outDir) => throw new NotImplementedException();
}

internal class NetSdkSarifGenerator : SarifGenerator
{
    public override ErrorCodePrefix Prefix => ErrorCodePrefix.NETSDK;
    public override Uri GitRepository => new("https://github.com/dotnet/docs");
    public override string DocsDirectory => "docs/core/tools/sdk-errors";

    protected override SarifLog DocsToSarif(string docsDir, string outDir) => throw new NotImplementedException();
}

internal class NuGetSarifGenerator : SarifGenerator
{
    public override ErrorCodePrefix Prefix => ErrorCodePrefix.NU;
    public override Uri GitRepository => new("https://github.com/NuGet/docs.microsoft.com-nuget");
    public override string DocsDirectory => "docs/reference/errors-and-warnings";

    protected override SarifLog DocsToSarif(string docsDir, string outDir)
    {
        var rules = new List<ReportingDescriptor>();
        foreach (var mdFile in Directory.EnumerateFiles(docsDir, "*.md").Order()) {
            var mdText = File.ReadAllText(mdFile);

            var (helpDoc, yaml) = ParseMarkdownWithYaml(mdText);
            helpDoc.RemoveAll(helpDoc.Descendants<YamlFrontMatterBlock>());
            var help = GenerateMarkdown(helpDoc);

            var quoteDoc = ParseMarkdown(mdText);
            quoteDoc.RemoveAll(quoteDoc.Except(quoteDoc.OfType<QuoteBlock>()));
            var quote = GenerateMarkdown(quoteDoc).ReplaceLineEndings("\n");
            if (quote.IsEmpty)
                quote = "<???>"; // 1000, 1500, 1801, 1802, 1803, 1900, 1905, 3035, 3038, 5000, 5500

            foreach (var keyword in yaml!["f1_keywords"].Values) {
                var helpUri = new Uri($"https://learn.microsoft.com/nuget/reference/errors-and-warnings/{keyword.Value?.ToLowerInvariant()}");
                var links =
                    $"""
                    See also:
                    * [Documentation]({helpUri})
                    """;
                var fullHelp = $"{help}\n\n{links}".ReplaceLineEndings("\n");

                rules.Add(new() {
                    Id = keyword.Value,
                    FullDescription = new() {
                        Text = quote,
                        Markdown = quote,
                    },
                    Help = new() {
                        Text = fullHelp,
                        Markdown = fullHelp,
                    },
                    HelpUri = helpUri,
                    Properties = yaml.Properties.ScalarProperties
                        .ToDictionary(p => p.Key.Value ?? "", p => p.Value.Value ?? ""),
                });
            }
        }

        return new() {
            Version = SarifVersion.Current,
            Runs = [
                new() {
                    Tool = new() {
                        Driver = new() {
                            Name = "NuGet",
                            Rules = rules,
                        },
                    },
                },
            ],
        };
    }
}