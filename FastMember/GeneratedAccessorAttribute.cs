using System;
using System.ComponentModel;
#if NET
using System.Diagnostics.CodeAnalysis;
#endif

namespace FastMember
{
    /// <summary>
    /// Associates a type with the accessor that was generated for it when it was compiled. This is for use by generated code only.
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
    public sealed class GeneratedAccessorAttribute : Attribute
    {
        /// <summary>
        /// Used on the type itself
        /// </summary>
        public GeneratedAccessorAttribute(
#if NET
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
#endif
            Type accessorType)
        {
            AccessorType = accessorType;
        }

        /// <summary>
        /// Used on the assembly that contains the type, for types that can't be annotated
        /// </summary>
        public GeneratedAccessorAttribute(Type type,
#if NET
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
#endif
            Type accessorType)
        {
            Type = type;
            AccessorType = accessorType;
        }

        /// <summary>
        /// The type that the accessor is for; null if it is the type that has this attribute
        /// </summary>
        public Type Type { get; }

        /// <summary>
        /// The accessor, which must be a <see cref="GeneratedTypeAccessor"/>
        /// </summary>
#if NET
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
#endif
        public Type AccessorType { get; }
    }
}
