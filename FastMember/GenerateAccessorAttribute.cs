using System;

namespace FastMember
{
    /// <summary>
    /// Requests that the accessor for a type is generated when it is compiled, rather than at runtime. This is
    /// not needed if the type is used directly with TypeAccessor, ObjectAccessor or ObjectReader in the same
    /// project, as those are detected automatically.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
    public sealed class GenerateAccessorAttribute : Attribute
    {
        /// <summary>
        /// Generate an accessor for the type that has this attribute
        /// </summary>
        public GenerateAccessorAttribute() { }

        /// <summary>
        /// Generate an accessor for the specified type, which must be defined in the same project
        /// </summary>
        public GenerateAccessorAttribute(Type type) { Type = type; }

        /// <summary>
        /// The type to generate an accessor for, if this is an assembly-level attribute
        /// </summary>
        public Type? Type { get; }
    }
}
