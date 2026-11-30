using System.Reflection;

namespace ForzaTuningAgent;

public static class AgentInfo
{
    /// <summary>The agent version, e.g. "0.1.0". Set at build time with <c>-p:Version=</c>.</summary>
    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        var informational = typeof(AgentInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var metadata = informational.IndexOf('+');
        return metadata < 0 ? informational : informational[..metadata];
    }
}
