// netstandard2.1 has no IsExternalInit, which `init` properties and records need.
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}
