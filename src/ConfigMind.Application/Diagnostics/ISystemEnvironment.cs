namespace ConfigMind.Application.Diagnostics;

/// <summary>
/// Port for facts about the running process and its storage locations.
/// Implemented in Infrastructure so that Application stays free of OS-specific code.
/// </summary>
public interface ISystemEnvironment
{
    string ApplicationVersion { get; }

    string RuntimeDescription { get; }

    string OperatingSystemDescription { get; }

    string ProcessArchitecture { get; }

    string DataDirectory { get; }

    string LogDirectory { get; }
}
