using System;
using System.Diagnostics.CodeAnalysis;
using System.Dynamic;


namespace FastMember
{
    /// <summary>
    /// Represents an individual object, allowing access to members by-name
    /// </summary>
    public abstract class ObjectAccessor
    {
        /// <summary>
        /// Get or Set the value of a named member for the underlying object
        /// </summary>
        public abstract object? this[string name] { get; set; }
        /// <summary>
        /// The object represented by this instance
        /// </summary>
        public abstract object Target { get; }
        /// <summary>
        /// Get the value of a named member for the underlying object, if there is a member with that name that can be read
        /// </summary>
        /// <returns>Whether the value was read; this is false only because of the name</returns>
        /// <exception cref="NotSupportedException">The object is a dynamic object other than <see cref="ExpandoObject"/>.</exception>
        public virtual bool TryGet(string name, out object? value) => throw new NotSupportedException();
        /// <summary>
        /// Set the value of a named member for the underlying object, if there is a member with that name that can be written
        /// </summary>
        /// <returns>Whether the value was written; this is false only because of the name, so a value of the wrong type is an exception as usual</returns>
        /// <exception cref="NotSupportedException">The object is a dynamic object other than <see cref="ExpandoObject"/>.</exception>
        public virtual bool TrySet(string name, object? value) => throw new NotSupportedException();
        /// <summary>
        /// Use the target types definition of equality
        /// </summary>
        public override bool Equals(object? obj)
        {
            return Target.Equals(obj);
        }
        /// <summary>
        /// Obtain the hash of the target object
        /// </summary>
        public override int GetHashCode()
        {
            return Target.GetHashCode();
        }
        /// <summary>
        /// Use the target's definition of a string representation
        /// </summary>
        public override string? ToString()
        {
            return Target.ToString();
        }

        /// <summary>
        /// Wraps an individual object, allowing by-name access to that instance
        /// </summary>
        [RequiresUnreferencedCode(TypeHelpers.TrimmingMessage)]
        public static ObjectAccessor Create(object target)
        {
            return Create(target, false);
        }
        /// <summary>
        /// Wraps an individual object, allowing by-name access to that instance
        /// </summary>
        [RequiresUnreferencedCode(TypeHelpers.TrimmingMessage)]
        public static ObjectAccessor Create(object target, bool allowNonPublicAccessors)
        {
            return Create(target, allowNonPublicAccessors, false);
        }

        /// <summary>
        /// Wraps an individual object, allowing by-name access to that instance.
        /// </summary>
        /// <param name="target">The instance to access.</param>
        /// <param name="allowNonPublicAccessors">Whether to include non-public fields and properties, and the non-public accessors of public properties</param>
        /// <param name="ignoreCase">Whether to fall back from an exact match to an ordinal case-insensitive match.</param>
        /// <exception cref="NotSupportedException">Case-insensitive lookup was requested for a dynamic object other than <see cref="ExpandoObject"/>.</exception>
        /// <remarks>An ambiguous fallback lookup throws <see cref="System.Reflection.AmbiguousMatchException"/> when reading or writing.</remarks>
        [RequiresUnreferencedCode(TypeHelpers.TrimmingMessage)]
        public static ObjectAccessor Create(object target, bool allowNonPublicAccessors, bool ignoreCase)
        {
            if (target == null) throw new ArgumentNullException("target");
            IDynamicMetaObjectProvider? dlr = target as IDynamicMetaObjectProvider;
            if (!ignoreCase && dlr != null) return new DynamicWrapper(dlr); // use the DLR
            return new TypeAccessorWrapper(target, TypeAccessor.Create(target.GetType(), allowNonPublicAccessors, ignoreCase));
        }
        sealed class TypeAccessorWrapper : ObjectAccessor
        {
            private readonly object target;
            private readonly TypeAccessor accessor;
            public TypeAccessorWrapper(object target, TypeAccessor accessor)
            {
                this.target = target;
                this.accessor = accessor;
            }
            public override object? this[string name]
            {
                get { return accessor[target, name]; }
                set { accessor[target, name] = value; }
            }
            public override bool TryGet(string name, out object? value) => accessor.TryGet(target, name, out value);
            public override bool TrySet(string name, object? value) => accessor.TrySet(target, name, value);
            public override object Target
            {
                get { return target; }
            }
        }
        sealed class DynamicWrapper : ObjectAccessor
        {
            private readonly IDynamicMetaObjectProvider target;
            public override object Target
            {
                get { return target; }
            }
            public DynamicWrapper(IDynamicMetaObjectProvider target)
            {
                this.target = target;
            }
            public override object? this[string name]
            {
                get { return CallSiteCache.GetValue(name, target); }
                set { CallSiteCache.SetValue(name, target, value); }
            }
            public override bool TryGet(string name, out object? value) => CallSiteCache.TryGetValue(name, target, out value);
            public override bool TrySet(string name, object? value) => CallSiteCache.TrySetValue(name, target, value);

        }
    }

}
