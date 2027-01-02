using Xunit;

namespace FastMemberTests
{
    internal static class Requires
    {
        public static bool CanCreateCode =>
#if NET
            System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported;
#else
            true;
#endif

        /// <summary>
        /// Skips a test with native AOT, because it is for something that needs to create code at runtime
        /// </summary>
        public static void RuntimeCode(bool when = true) => Assert.SkipUnless(CanCreateCode || !when, "Needs to create code at runtime");
    }
}
