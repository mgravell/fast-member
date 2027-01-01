# Compatibility test libraries

These two projects stand in for existing libraries that were compiled against FastMember 1.5.0. They are only used by the tests, and are never published.

| Project | Compiled against |
| --- | --- |
| `Compat.Unsigned` | the `FastMember` 1.5.0 package |
| `Compat.Signed` | the `FastMember.Signed` 1.5.0 package |

`FastMember.Tests` references both, but runs them against the current code. This is what happens when an application updates FastMember while one of its other dependencies was built against 1.5.0. The checks are in [CompatTests.cs](../CompatTests.cs).

## Why this needs testing

Since 2.0, `FastMember.Signed` contains the code, and `FastMember` is an unsigned assembly that forwards to it. On .NET Framework, code compiled against the unsigned 1.x `FastMember` cannot load a strong-named replacement, and a binding redirect doesn't help. Signing `FastMember` would therefore break those libraries, while still working on modern .NET.

## Please don't update the package versions

The references are pinned to 1.5.0 on purpose, and Dependabot ignores them. They are also marked `PrivateAssets="all"`, so that the old packages don't reach the test project.
