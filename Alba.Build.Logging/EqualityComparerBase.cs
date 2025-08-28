using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis.Sarif;

namespace Alba.Build.Logging;

internal abstract class EqualityComparerBase<T> : IEqualityComparer<T>
{
    public virtual bool Equals([NotNullWhen(true)] T? x, [NotNullWhen(true)] T? y) =>
        x is not null && y is not null && x.GetType() == y.GetType();

    public abstract int GetHashCode(T obj);

    protected int GetCollectionHashCode<TItem>(IEnumerable<TItem> collection, Func<TItem, int> getHashCode) =>
        collection.Aggregate(17, (v, i) => unchecked(v * 31 + (i != null ? getHashCode(i) : 0)));
}

internal class ArtifactLocationComparer : EqualityComparerBase<Artifact>
{
    public static readonly ArtifactLocationComparer Instance = new();

    public override bool Equals(Artifact? x, Artifact? y) =>
        ReferenceEquals(x, y) || base.Equals(x, y) &&
        x.Location?.Uri == y.Location?.Uri &&
        x.Location?.UriBaseId == y.Location?.UriBaseId;

    public override int GetHashCode(Artifact obj) =>
        HashCode.Combine(
            obj.Location?.Uri,
            obj.Location?.UriBaseId
        );
}

internal class ReportingDescriptorIdComparer : EqualityComparerBase<ReportingDescriptor>
{
    public static readonly ReportingDescriptorIdComparer Instance = new();

    public override bool Equals(ReportingDescriptor? x, ReportingDescriptor? y) =>
        ReferenceEquals(x, y) || base.Equals(x, y) &&
        x.Id == y.Id &&
        x.Name == y.Name &&
        x.HelpUri == y.HelpUri;

    public override int GetHashCode(ReportingDescriptor obj) =>
        HashCode.Combine(
            obj.Id,
            obj.Name,
            obj.HelpUri
        );
}

internal class ResultIdComparer : EqualityComparerBase<Result>
{
    public static readonly ResultIdComparer Instance = new();

    public override bool Equals(Result? x, Result? y) =>
        ReferenceEquals(x, y) || base.Equals(x, y) &&
        x.RuleId == y.RuleId &&
        x.Message?.ValueEquals(y.Message) == true &&
        x.Locations?.SequenceEqual(y.Locations, Location.ValueComparer) == true;

    public override int GetHashCode(Result obj) =>
        HashCode.Combine(
            obj.RuleId,
            obj.Message.ValueGetHashCode(),
            GetCollectionHashCode(obj.Locations, o => o.ValueGetHashCode())
        );
}