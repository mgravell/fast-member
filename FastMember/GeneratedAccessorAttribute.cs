using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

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
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
            Type accessorType)
        {
            AccessorType = accessorType;
        }

        /// <summary>
        /// Used on the assembly that contains the type, for types that can't be annotated
        /// </summary>
        public GeneratedAccessorAttribute(Type type,
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
            Type accessorType)
        {
            Type = type;
            AccessorType = accessorType;
        }

        /// <summary>
        /// The type that the accessor is for; null if it is the type that has this attribute
        /// </summary>
        public Type? Type { get; }

        /// <summary>
        /// The accessor, which must be a <see cref="GeneratedTypeAccessor"/>
        /// </summary>
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
        public Type AccessorType { get; }
    }
}
