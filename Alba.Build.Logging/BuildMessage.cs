using System.Diagnostics.CodeAnalysis;
using Microsoft.Build.Framework;
using Microsoft.CodeAnalysis.Sarif;

namespace Alba.Build.Logging;

public class BuildMessage
{
    [field: MaybeNull]
    public static IComparer<BuildMessage> Comparer =>
        field ??= ComparerBuilder<BuildMessage>
            .OrderBy(m => m.Code)
            .ThenBy(m => m.HelpLink).ThenBy(m => m.Message)
            .ThenBy(m => m.File).ThenBy(m => m.LineNumber).ThenBy(m => m.ColumnNumber);

    public string? Message { get; set; }
    public string? Subcategory { get; set; }
    public string? Code { get; set; }
    public string? File { get; set; }
    public string? ProjectFile { get; set; }
    public string? HelpKeyword { get; set; }
    public string? HelpLink { get; set; }
    public string? SenderName { get; set; }
    public int LineNumber { get; set; }
    public int ColumnNumber { get; set; }
    public int EndLineNumber { get; set; }
    public int EndColumnNumber { get; set; }
    public int ThreadId { get; set; }
    public DateTime Timestamp { get; set; }
    public FailureLevel Level { get; set; }
    public MessageImportance? MessageImportance { get; set; }

    public BuildMessage(BuildMessageEventArgs e)
    {
        Message = e.Message;
        Subcategory = e.Subcategory;
        Code = e.Code;
        File = e.File;
        ProjectFile = e.ProjectFile;
        HelpKeyword = e.HelpKeyword;
        HelpLink = null;
        SenderName = e.SenderName;
        LineNumber = e.LineNumber;
        ColumnNumber = e.ColumnNumber;
        EndLineNumber = e.EndLineNumber;
        EndColumnNumber = e.EndColumnNumber;
        ThreadId = e.ThreadId;
        Timestamp = e.Timestamp;
        Level = FailureLevel.Note;
        MessageImportance = e is CriticalBuildMessageEventArgs ? null : e.Importance;
    }

    public BuildMessage(BuildWarningEventArgs e)
    {
        Message = e.Message;
        Subcategory = e.Subcategory;
        Code = e.Code;
        File = e.File;
        ProjectFile = e.ProjectFile;
        HelpKeyword = e.HelpKeyword;
        HelpLink = e.HelpLink;
        SenderName = e.SenderName;
        LineNumber = e.LineNumber;
        ColumnNumber = e.ColumnNumber;
        EndLineNumber = e.EndLineNumber;
        EndColumnNumber = e.EndColumnNumber;
        ThreadId = e.ThreadId;
        Timestamp = e.Timestamp;
        Level = FailureLevel.Warning;
    }

    public BuildMessage(BuildErrorEventArgs e)
    {
        Message = e.Message;
        Subcategory = e.Subcategory;
        Code = e.Code;
        File = e.File;
        ProjectFile = e.ProjectFile;
        HelpKeyword = e.HelpKeyword;
        HelpLink = e.HelpLink;
        SenderName = e.SenderName;
        LineNumber = e.LineNumber;
        ColumnNumber = e.ColumnNumber;
        EndLineNumber = e.EndLineNumber;
        EndColumnNumber = e.EndColumnNumber;
        ThreadId = e.ThreadId;
        Timestamp = e.Timestamp;
        Level = FailureLevel.Error;
    }
}