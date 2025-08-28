using Markdig.Syntax;

namespace Alba.Build.Logging.Cli;

internal static class MarkdownExts
{
    extension(MarkdownObject @this)
    {
        public Range Range => new(@this.Span.Start, @this.Span.End + 1);
    }
}