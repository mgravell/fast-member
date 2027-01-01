using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace FastMember
{

    internal static class TypeHelpers
    {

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
        public static PropertyInfo[] GetTypeAndInterfaceProperties(this Type type, BindingFlags flags)
        {
            return !type.IsInterface ? type.GetProperties(flags) : (new[] { type }).Concat(type.GetInterfaces()).SelectMany(i => i.GetProperties(flags)).ToArray();
        }

        /// <summary>
        /// Gets the non-public instance fields and properties, including private members of base types, most
        /// derived first. Names can be repeated. Indexers, explicit interface implementations and
        /// compiler-generated members are not included.
        /// </summary>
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
