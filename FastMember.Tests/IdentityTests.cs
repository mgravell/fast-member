using System;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    public class IdentityTests
    {
        [Fact]
        public void AssemblyIdentityIsFixed()
        {
            // changing any of this breaks everything that was compiled against an earlier 2.x
            var name = typeof(TypeAccessor).Assembly.GetName();
            Assert.Equal("FastMember", name.Name);
            Assert.Equal(new Version(2, 0, 0, 0), name.Version);
            Assert.Equal("9E-8F-22-70-3B-EF-9A-29", BitConverter.ToString(name.GetPublicKeyToken()));
        }
    }
}
