using System.Runtime.CompilerServices;

// The SDK's own Editor tools and EditMode tests use the shared internal helpers
// (request serializer, error mapper, URL policy) instead of reflection.
[assembly: InternalsVisibleTo("Peek.LoreMind.Editor")]
[assembly: InternalsVisibleTo("LoreMind.Tests.Editor")]
