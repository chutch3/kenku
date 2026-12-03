using System.Reflection;

namespace API.Platform;

/// <summary>The running build's identity. Release builds carry the semantic version (and "+commit")
/// the pipeline stamps into the assembly; dev builds fall back to local git info. Docker builds have
/// no .git in the build context, so the git fields can be empty there.</summary>
public record VersionResponse(string Version, string Commit, DateTime BuiltAt);
