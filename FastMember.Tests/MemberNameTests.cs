using System;
using System.Dynamic;
using System.Globalization;
using System.Reflection;
using FastMember;
using Microsoft.CSharp.RuntimeBinder;
using Xunit;

namespace FastMemberTests
{
    public class MemberNameTests
    {
        [Fact]
        public void DefaultLookupRequiresExactCaseForAnUnambiguousName()
        {
            var accessor = ObjectAccessor.Create(new SingleName { Name = "original" });

            Assert.Equal("original", accessor["Name"]);
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = accessor["name"]; });
        }

        [Theory]
        [InlineData(typeof(PublicNames))]
        [InlineData(typeof(PrivateNames))]
        public void DefaultLookupKeepsNamesThatDifferOnlyByCaseSeparate(Type type)
        {
            var target = Activator.CreateInstance(type, true);
            var accessor = ObjectAccessor.Create(target);
            accessor["Name"] = "upper";
            accessor["name"] = "lower";

            Assert.Equal("upper", accessor["Name"]);
            Assert.Equal("lower", accessor["name"]);
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = accessor["NAME"]; });
            Assert.Throws<ArgumentOutOfRangeException>(() => { accessor["NAME"] = "other"; });
        }

        [Fact]
        public void ExpandoCanAddAnotherNameThatDiffersOnlyByCase()
        {
            var accessor = ObjectAccessor.Create(new ExpandoObject());
            accessor["Name"] = "upper";
            Assert.Throws<RuntimeBinderException>(() => { _ = accessor["name"]; });

            accessor["name"] = "lower";
            Assert.Equal("upper", accessor["Name"]);
            Assert.Equal("lower", accessor["name"]);
            Assert.Throws<RuntimeBinderException>(() => { _ = accessor["NAME"]; });
        }

        [Theory]
        [InlineData(typeof(PublicNames))]
        [InlineData(typeof(PrivateNames))]
        public void IgnoreCasePrefersExactNamesAndRejectsAmbiguousFallbacks(Type type)
        {
            var target = Activator.CreateInstance(type, true);
            var accessor = ObjectAccessor.Create(target, false, ignoreCase: true);
            accessor["Name"] = "upper";
            accessor["name"] = "lower";

            Assert.Throws<AmbiguousMatchException>(() => { _ = accessor["NAME"]; });
            Assert.Throws<AmbiguousMatchException>(() => { accessor["NAME"] = "other"; });
            Assert.Equal("upper", accessor["Name"]);
            Assert.Equal("lower", accessor["name"]);
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = accessor["missing"]; });
        }

        [Fact]
        public void IgnoreCaseUsesOrdinalMatchingAndKeepsTheDefaultCacheSeparate()
        {
            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                var type = typeof(PublicNames);
                var exact = TypeAccessor.Create(type);
                var accessor = TypeAccessor.Create(type, false, ignoreCase: true);
                Assert.Same(accessor, TypeAccessor.Create(type, false, ignoreCase: true));
                Assert.NotSame(exact, accessor);
                Assert.True(accessor.CreateNewSupported);
                var target = Assert.IsType<PublicNames>(accessor.CreateNew());

                accessor[target, "identifier"] = 42;
                Assert.Equal(42, target.Identifier);
                Assert.Equal(42, accessor[target, "IDENTIFIER"]);
                Assert.Throws<ArgumentOutOfRangeException>(() => { _ = exact[target, "identifier"]; });
                Assert.Throws<ArgumentOutOfRangeException>(() => { _ = accessor[target, "ıdentifier"]; });
                Assert.True(accessor.GetMembersSupported);
                Assert.Equal(exact.GetMembers().Count, accessor.GetMembers().Count);
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        [Fact]
        public void IgnoreCaseRespectsNonPublicAccessorSetting()
        {
            Requires.RuntimeCode();
            var target = new PublicNames();
            var publicOnly = TypeAccessor.Create(typeof(PublicNames), false, ignoreCase: true);
            var nonPublic = TypeAccessor.Create(typeof(PublicNames), true, ignoreCase: true);
            Assert.Throws<ArgumentOutOfRangeException>(() => { publicOnly[target, "locked"] = 42; });
            nonPublic[target, "locked"] = 42;
            Assert.Equal(42, publicOnly[target, "LOCKED"]);
        }

        [Fact]
        public void ExpandoIgnoreCaseResolvesCurrentNamesAndRejectsAmbiguousFallbacks()
        {
            var target = new ExpandoObject();
            var exact = ObjectAccessor.Create(target);
            var accessor = ObjectAccessor.Create(target, false, ignoreCase: true);
            accessor["Name"] = "original";
            accessor["name"] = "updated";
            Assert.Equal("updated", exact["Name"]);
            Assert.Equal("updated", accessor["NAME"]);
            Assert.Throws<RuntimeBinderException>(() => { _ = exact["name"]; });

            exact["name"] = "lower";
            Assert.Throws<AmbiguousMatchException>(() => { _ = accessor["NAME"]; });
            Assert.Throws<AmbiguousMatchException>(() => { accessor["NAME"] = "other"; });
            Assert.Equal("updated", accessor["Name"]);
            Assert.Equal("lower", accessor["name"]);
        }

        [Fact]
        public void IgnoreCaseRejectsCustomDynamicObjects()
        {
            Assert.Throws<NotSupportedException>(() => ObjectAccessor.Create(new CustomDynamic(), false, ignoreCase: true));
        }

        internal sealed class SingleName { public string Name { get; set; } }
        private sealed class CustomDynamic : DynamicObject { }

        [GenerateAccessor]
        public sealed class PublicNames
        {
            public string Name { get; set; }
            public string name { get; set; }
            public int Identifier;
            public int Locked { get; private set; }
        }

        [GenerateAccessor]
        internal sealed class PrivateNames
        {
            public string Name { get; set; }
            public string name { get; set; }
        }
    }
}
