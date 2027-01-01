using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
#if NET
using System.Diagnostics.CodeAnalysis;
#endif

namespace FastMember
{
    /// <summary>
    /// The base type for accessors that are generated when a type is compiled. This is for use by generated code only.
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public abstract class GeneratedTypeAccessor : TypeAccessor
    {
#if NET
        private const DynamicallyAccessedMemberTypes MemberTypes = DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.Interfaces;
        [DynamicallyAccessedMembers(MemberTypes)]
#endif
        private readonly Type type;
        private MemberSet members;

        /// <summary>
        /// Creates a new instance for the specified type
        /// </summary>
        protected GeneratedTypeAccessor(
#if NET
            [DynamicallyAccessedMembers(MemberTypes)]
#endif
            Type type)
        {
            this.type = type ?? throw new ArgumentNullException(nameof(type));
        }

        /// <summary>
        /// Can this type be queried for member availability?
        /// </summary>
        public sealed override bool GetMembersSupported => true;

        /// <summary>
        /// Query the members available for this type
        /// </summary>
        public sealed override MemberSet GetMembers() => members ?? (members = new MemberSet(type, false));

        /// <summary>
        /// Creates the exception for a name that does not match any member
        /// </summary>
        protected Exception NotFound(string name) => name == null
            ? new ArgumentNullException(nameof(name))
            : (Exception)new ArgumentOutOfRangeException(nameof(name), name, GetNotFoundMessage(type));

        /// <summary>
        /// Creates the exception for a member that cannot be read
        /// </summary>
        protected Exception CannotRead(string name) => new ArgumentOutOfRangeException(nameof(name), name, GetCannotAccessMessage(type, true));

        /// <summary>
        /// Creates the exception for a member that cannot be written
        /// </summary>
        protected Exception CannotWrite(string name) => new ArgumentOutOfRangeException(nameof(name), name, GetCannotAccessMessage(type, false));

        // the accessors declared by each assembly, by type; weak, so as not to keep the assembly alive
        private static readonly ConditionalWeakTable<Assembly, Hashtable> accessorsByAssembly = new ConditionalWeakTable<Assembly, Hashtable>();

        // Neither kind of attribute is inherited: the accessor for a base type does not know about the members
        // of the derived type, so a derived type needs its own, or is handled at runtime.
        internal static TypeAccessor TryCreate(Type type)
        {
            if (type.IsArray || type.IsPointer || type.IsByRef) return null;

            foreach (GeneratedAccessorAttribute attrib in type.GetCustomAttributes(typeof(GeneratedAccessorAttribute), false))
            {
                if (attrib.Type == null) return (TypeAccessor)Activator.CreateInstance(attrib.AccessorType);
            }

            var found = (GeneratedAccessorAttribute)accessorsByAssembly.GetValue(type.Assembly, GetAccessors)[type];
            return found == null ? null : (TypeAccessor)Activator.CreateInstance(found.AccessorType);
        }

        private static Hashtable GetAccessors(Assembly assembly)
        {
            var result = new Hashtable();
            foreach (GeneratedAccessorAttribute attrib in assembly.GetCustomAttributes(typeof(GeneratedAccessorAttribute), false))
            {
                if (attrib.Type != null) result[attrib.Type] = attrib;
            }
            return result;
        }
    }
}
