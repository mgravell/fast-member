using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;

namespace FastMember
{
    /// <summary>
    /// Represents an abstracted view of the members defined for a type
    /// </summary>
    public sealed class MemberSet : IEnumerable<Member>, IList<Member>
    {
        Member[] members;
        internal MemberSet([DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] Type type, bool allowNonPublicAccessors)
        {
            const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;
            var found = type.GetTypeAndInterfaceProperties(PublicInstance).Cast<MemberInfo>().Concat(type.GetFields(PublicInstance)).ToList();
            if (allowNonPublicAccessors)
            {
                var names = new HashSet<string>(found.Select(x => x.Name));
                found.AddRange(type.GetNonPublicMembers().Where(x => names.Add(x.Name)));
            }
            members = found.OrderBy(x => x.Name, StringComparer.InvariantCulture)
                .Select(member => new Member(member)).ToArray();
        }
        /// <summary>
        /// Return a sequence of all defined members
        /// </summary>
        public IEnumerator<Member> GetEnumerator()
        {
            foreach (var member in members) yield return member;
        }
        /// <summary>
        /// Get a member by index
        /// </summary>
        public Member this[int index]
        {
            get { return members[index]; }
        }
        /// <summary>
        /// The number of members defined for this type
        /// </summary>
        public int Count { get { return members.Length; } }
        Member IList<Member>.this[int index]
        {
            get { return members[index]; }
            set { throw new NotSupportedException(); }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() { return GetEnumerator(); }
        bool ICollection<Member>.Remove(Member item) { throw new NotSupportedException(); }
        void ICollection<Member>.Add(Member item) { throw new NotSupportedException(); }
        void ICollection<Member>.Clear() { throw new NotSupportedException(); }
        void IList<Member>.RemoveAt(int index) { throw new NotSupportedException(); }
        void IList<Member>.Insert(int index, Member item) { throw new NotSupportedException(); }

        bool ICollection<Member>.Contains(Member item)  => members.Contains(item);
        void ICollection<Member>.CopyTo(Member[] array, int arrayIndex) { members.CopyTo(array, arrayIndex); }
        bool ICollection<Member>.IsReadOnly { get { return true; } }
        int IList<Member>.IndexOf(Member member) { return Array.IndexOf<Member>(members, member); }

    }
    /// <summary>
    /// Represents an abstracted view of an individual member defined for a type
    /// </summary>
    public sealed class Member
    {
        private readonly MemberInfo member;
        private bool? isIndexer;
        internal Member(MemberInfo member)
        {
            this.member = member;
        }
        /// <summary>
        /// The ordinal of this member among other members.
        /// Returns -1 in case the ordinal is not set.
        /// </summary>
        public int Ordinal
        {
            get
            {
                var ordinalAttr = member.CustomAttributes.FirstOrDefault(p => p.AttributeType == typeof(OrdinalAttribute));

                if (ordinalAttr == null)
                {
                    return -1;
                }

                // OrdinalAttribute class must have only one constructor with a single argument.
                return Convert.ToInt32(ordinalAttr.ConstructorArguments.Single().Value);
            }
        }
        /// <summary>
        /// The name of this member
        /// </summary>
        public string Name { get { return member.Name; } }
        /// <summary>
        /// The type of value stored in this member
        /// </summary>
        public Type Type
        {
            get
            {
                if(member is FieldInfo) return ((FieldInfo)member).FieldType;
                if (member is PropertyInfo) return ((PropertyInfo)member).PropertyType;
                throw new NotSupportedException(member.GetType().Name);
            }
        }

        /// <summary>
        /// Is the attribute specified defined on this type
        /// </summary>
        public bool IsDefined(Type attributeType)
        {
            return IsDefined(attributeType, inherit: true);
        }

        /// <summary>
        /// Determines whether the specified attribute is defined on this member.
        /// </summary>
        /// <param name="attributeType">The attribute type to look for.</param>
        /// <param name="inherit">Whether to search overridden base members for inheritable attributes.</param>
        public bool IsDefined(Type attributeType, bool inherit)
        {
            if (attributeType == null) throw new ArgumentNullException(nameof(attributeType));
            return Attribute.IsDefined(member, attributeType, inherit);
        }

        /// <summary>
        /// Getting Attribute Type
        /// </summary>
        public Attribute? GetAttribute(Type attributeType, bool inherit)
            => Attribute.GetCustomAttribute(member, attributeType, inherit);

        /// <summary>
        /// Whether this member is a property with a public getter.
        /// </summary>
        /// <remarks>Reports the getter's visibility independently of the accessor's settings. This is always false for fields, which have no getter.</remarks>
        public bool HasPublicGetter => member is PropertyInfo property && property.GetGetMethod() != null;

        /// <summary>
        /// Whether this member is a property with a public setter.
        /// </summary>
        /// <remarks>Reports the setter's visibility independently of the accessor's settings or backing field access. This is always false for fields, which have no setter.</remarks>
        public bool HasPublicSetter => member is PropertyInfo property && property.GetSetMethod() != null;

        /// <summary>
        /// Whether this member can be written: a property with a setter (public or not), or a field that is not readonly.
        /// </summary>
        public bool CanWrite
        {
            get
            {
                switch (member)
                {
                    case PropertyInfo property: return property.CanWrite;
                    case FieldInfo f: return !f.IsInitOnly;
                    default: throw new NotSupportedException(member.MemberType.ToString());
                }
            }
        }

        /// <summary>
        /// Whether this member can be read: a property with a getter (public or not), or a field.
        /// </summary>
        public bool CanRead
        {
            get
            {
                switch (member)
                {
                    case PropertyInfo property: return property.CanRead;
                    case FieldInfo _: return true;
                    default: throw new NotSupportedException(member.MemberType.ToString());
                }
            }
        }

        /// <summary>
        /// Gets a value indicating whether this member is indexer.
        /// </summary>
        public bool IsIndexer
        {
            get
            {
                switch (member.MemberType)
                {
                    case MemberTypes.Property:
                        if (isIndexer == null)
                            isIndexer = ((PropertyInfo)member).GetIndexParameters().Length > 0;
                        return isIndexer.Value; 
                    default:
                        return false;
                }
            }
        }
    }
}
