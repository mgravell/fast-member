using System;
using System.Linq;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    public class MemberAttributeTests
    {
        [Fact]
        public void IsDefinedCanExcludeAttributesFromOverriddenProperties()
        {
            var members = TypeAccessor.Create(typeof(Derived)).GetMembers();
            var overridden = members.Single(member => member.Name == nameof(Derived.Value));
            var declared = members.Single(member => member.Name == nameof(Derived.Other));
            var attribute = typeof(MarkerAttribute);

            Assert.True(overridden.IsDefined(attribute));
            Assert.True(overridden.IsDefined(attribute, inherit: true));
            Assert.False(overridden.IsDefined(attribute, inherit: false));
            Assert.True(declared.IsDefined(attribute, inherit: false));
        }

        [AttributeUsage(AttributeTargets.Property, Inherited = true)]
        private sealed class MarkerAttribute : Attribute { }

        public class Base
        {
            [Marker]
            public virtual int Value { get; set; }
        }

        public class Derived : Base
        {
            public override int Value { get; set; }

            [Marker]
            public int Other { get; set; }
        }
    }
}
