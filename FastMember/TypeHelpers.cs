using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace FastMember
{

    internal static class TypeHelpers
    {
        /// <summary>What trimming must keep for a type that is accessed by name</summary>
        internal const DynamicallyAccessedMemberTypes AccessedMembers = DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields
            | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.Interfaces;

        internal const string TrimmingMessage = "Members of the type might be removed by trimming. Use TypeAccessor.Create(Type), or add [GenerateAccessor] to the type.";

        public static int Min(int x, int y)
        {
            return x < y ? x : y;
        }

        /// <summary>
        /// If type is a class, get its properties; if type is an interface, get its
        /// properties plus the properties of all the interfaces it inherits.
        /// </summary>
        /// <param name="type"></param>
        /// <param name="flags"></param>
        /// <returns></returns>
        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "For an inherited interface, a generated accessor refers to the properties")]
        public static PropertyInfo[] GetTypeAndInterfaceProperties([DynamicallyAccessedMembers(AccessedMembers)] this Type type, BindingFlags flags)
        {
            return !type.IsInterface ? type.GetProperties(flags) : (new[] { type }).Concat(type.GetInterfaces()).SelectMany(i => i.GetProperties(flags)).ToArray();
        }

        /// <summary>
        /// Gets the non-public instance fields and properties, including private members of base types, most
        /// derived first. Names can be repeated. Indexers, explicit interface implementations and
        /// compiler-generated members are not included.
        /// </summary>
        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Non-public access has RequiresUnreferencedCode")]
        [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Non-public access has RequiresUnreferencedCode")]
        public static IEnumerable<MemberInfo> GetNonPublicMembers(this Type type)
        {
            if (type.IsInterface) yield break;

            const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            for (; type != null && type != typeof(object); type = type.BaseType)
            {
                foreach (var prop in type.GetProperties(Flags))
                {
                    if (IsUsable(prop.Name, prop.PropertyType) && prop.GetIndexParameters().Length == 0) yield return prop;
                }
                foreach (var field in type.GetFields(Flags))
                {
                    if (IsUsable(field.Name, field.FieldType)) yield return field;
                }
            }

            // pointers can't be boxed
            bool IsUsable(string name, Type memberType) => name.IndexOfAny(unusableNameChars) < 0 && !memberType.IsPointer
#if NET
                && !memberType.IsFunctionPointer
#endif
                ;
        }
        // '.' is an explicit interface implementation; '<' is compiler-generated, such as a backing field
        private static readonly char[] unusableNameChars = { '.', '<' };

    }
}
