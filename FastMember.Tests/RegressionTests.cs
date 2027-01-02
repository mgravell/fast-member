using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    public class RegressionTests
    {
        [GenerateAccessor]
        public class GetOnly
        {
            public int Value { get; } = 5;
            public int Computed => 6;
            private int hidden;
            public int WriteOnly { set => hidden = value; }
            public int GetHidden() => hidden;
        }

        [GenerateAccessor]
        internal class PrivateGetOnly : GetOnly { }

        public class Fields
        {
            public int Mutable;
            public readonly int ReadOnly;
        }

        [Fact] // #87
        public void NonPublicAccessCanWriteGetOnlyAutoProperty()
        {
            Requires.RuntimeCode();
            var obj = new GetOnly();
            var accessor = TypeAccessor.Create(typeof(GetOnly), true);
            accessor[obj, "Value"] = 42;

            Assert.Equal(42, obj.Value);
            Assert.Equal(42, accessor[obj, "Value"]);
            Assert.Equal(6, accessor[obj, "Computed"]);
        }

        [Theory]
        [InlineData(typeof(GetOnly), false)]
        [InlineData(typeof(GetOnly), true)]
        [InlineData(typeof(PrivateGetOnly), false)]
        public void CanWriteWriteOnlyProperty(Type type, bool allowNonPublicAccessors)
        {
            Requires.RuntimeCode(when: allowNonPublicAccessors);
            var obj = (GetOnly)Activator.CreateInstance(type);
            TypeAccessor.Create(type, allowNonPublicAccessors)[obj, "WriteOnly"] = 43;
            Assert.Equal(43, obj.GetHidden());
        }

        [Theory] // #59
        [InlineData(AssemblyBuilderAccess.Run)]
        [InlineData(AssemblyBuilderAccess.RunAndCollect)]
        public void CanUseTypesFromDynamicAssemblies(AssemblyBuilderAccess access)
        {
            Requires.RuntimeCode();
            var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("dynamic_" + access), access);
            var builder = assembly.DefineDynamicModule("module").DefineType("Foo", TypeAttributes.Public);
            builder.DefineField("Value", typeof(int), FieldAttributes.Public);
            var type = builder.CreateTypeInfo().AsType();

            Check(type, "Value", 42);
            Check(typeof(KeyValuePair<,>).MakeGenericType(type, typeof(int)), "Value", 0);

            void Check(Type t, string name, int expected)
            {
                var accessor = TypeAccessor.Create(t);
                var obj = Activator.CreateInstance(t);
                if (expected != 0) accessor[obj, name] = expected;
                Assert.Equal(expected, accessor[obj, name]);
            }
        }

        [Theory] // #6
        [InlineData(typeof(GetOnly), "Missing", true, "not found")]
        [InlineData(typeof(GetOnly), "Missing", false, "not found")]
        [InlineData(typeof(GetOnly), "WriteOnly", true, "cannot be read")]
        [InlineData(typeof(GetOnly), "Value", false, "cannot be written")]
        [InlineData(typeof(PrivateGetOnly), "Missing", true, "not found")]
        [InlineData(typeof(PrivateGetOnly), "Missing", false, "not found")]
        [InlineData(typeof(PrivateGetOnly), "WriteOnly", true, "cannot be read")]
        [InlineData(typeof(PrivateGetOnly), "Value", false, "cannot be written")]
        public void ErrorsNameTheMember(Type type, string name, bool read, string reason)
        {
            var obj = Activator.CreateInstance(type);
            var accessor = TypeAccessor.Create(type);
            var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            {
                if (read) _ = accessor[obj, name];
                else accessor[obj, name] = 1;
            });
            Assert.Equal("name", ex.ParamName);
            Assert.Equal(name, ex.ActualValue);
            Assert.Contains(reason, ex.Message);
            Assert.Contains(name, ex.Message);
            Assert.Contains(type.Name, ex.Message);
        }

        [Fact] // #44
        public void CanReadAndWriteAreAvailableForFields()
        {
            var members = TypeAccessor.Create(typeof(Fields)).GetMembers().ToDictionary(x => x.Name);
            Assert.True(members["Mutable"].CanRead);
            Assert.True(members["Mutable"].CanWrite);
            Assert.True(members["ReadOnly"].CanRead);
            Assert.False(members["ReadOnly"].CanWrite);
        }

        [Fact] // #39, #67
        public void ReaderNeedsColumns()
        {
            Requires.RuntimeCode();
            Assert.Contains("System.Int64", Assert.Throws<InvalidOperationException>(() => ObjectReader.Create(new long[] { 1, 2 })).Message);
            Assert.Throws<InvalidOperationException>(() => ObjectReader.Create(new List<object> { new Fields() }));

            using (var reader = new ObjectReader(typeof(Fields), new List<object> { new Fields() }))
            {
                Assert.Equal(2, reader.FieldCount);
            }
        }

        [Fact] // #71
        public void ReaderRejectsUnknownMembers()
        {
            var ex = Assert.Throws<ArgumentOutOfRangeException>(() => ObjectReader.Create(new[] { new Fields() }, "Mutable", "Missing"));
            Assert.Equal("members", ex.ParamName);
            Assert.Equal("Missing", ex.ActualValue);
        }

        [Fact] // #38
        public void FileVersionIsComplete()
        {
            Assert.SkipUnless(Requires.CanCreateCode, "There is no separate assembly with native AOT");
            var version = FileVersionInfo.GetVersionInfo(typeof(TypeAccessor).Assembly.Location).FileVersion;
            Assert.Equal(4, version.Split('.').Length);
        }
    }
}
