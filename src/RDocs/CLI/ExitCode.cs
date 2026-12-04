namespace RDocs.CLI;

/// <summary>
/// Defines the process exit codes exposed by the command-line application.
/// </summary>
public enum ExitCode
{
    /// <summary>
    /// Indicates that the requested operation completed successfully.
    /// </summary>
    Success = 0,

    /// <summary>
    /// Indicates that loading or rendering the document failed.
    /// </summary>
    ProcessingFailure = 1,

    /// <summary>
    /// Indicates that the command line could not be parsed.
    /// </summary>
    UsageFailure = 2
}
