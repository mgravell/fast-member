using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace FastMember.Generator
{
    // Everything here is plain data with value equality, so that the compiler can tell when nothing relevant has
    // changed, and so that symbols (and the compilations that they belong to) are not kept alive.

    internal enum AccessKind
    {
        None,
        Direct,
        /// <summary>C# doesn't allow it (readonly and init), so uses UnsafeAccessor</summary>
        Unsafe,
    }

    /// <param name="Name">The name, as seen at runtime</param>
    /// <param name="Type">The type to cast values to; null if no cast is needed</param>
    /// <param name="DeclaringType">The declaring type</param>
    /// <param name="IsHidden">Whether the target must be cast to the declaring type to see the member</param>
    internal sealed record MemberModel(string Name, string? Type, string DeclaringType, bool IsHidden, bool IsField, AccessKind Read, AccessKind Write);

    /// <param name="Declaration">For example "partial class Foo"</param>
    internal sealed record PartialType(string Declaration);

    /// <param name="Type">The fully qualified type</param>
    /// <param name="Name">A name for the accessor that is unique to the type</param>
    /// <param name="Namespace">The namespace of the type; only used with <paramref name="Partials"/></param>
    /// <param name="Partials">The type and its containing types, outermost first, if they are all partial; otherwise empty</param>
    internal sealed record AccessorModel(string Type, string Name, string? Namespace, EquatableArray<PartialType> Partials, bool IsStruct, AccessKind Create, EquatableArray<MemberModel> Members, EquatableArray<string> InheritedInterfaces);

    internal sealed record LocationModel(string Path, TextSpan Span, LinePositionSpan LineSpan)
    {
        public static LocationModel? Create(Location? location)
            => location?.SourceTree is null ? null : new(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
        public Location ToLocation() => Location.Create(Path, Span, LineSpan);
    }

    internal sealed record FailureModel(string Type, string Reason, LocationModel? Location);

    /// <summary>Either a model or a failure</summary>
    internal sealed record Candidate(AccessorModel? Accessor, FailureModel? Failure);

    internal readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IEnumerable<T> where T : IEquatable<T>
    {
        private readonly ImmutableArray<T> values;
        public EquatableArray(ImmutableArray<T> values) => this.values = values;
        private ImmutableArray<T> Values => values.IsDefault ? ImmutableArray<T>.Empty : values;
        public int Length => Values.Length;
        public T this[int index] => Values[index];
        public bool Equals(EquatableArray<T> other) => Values.SequenceEqual(other.Values);
        public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);
        public override int GetHashCode()
        {
            int hash = Values.Length;
            foreach (var value in Values) hash = unchecked((hash * 31) + value.GetHashCode());
            return hash;
        }
        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Values).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
