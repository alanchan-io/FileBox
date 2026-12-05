namespace FileBox.Models;

public sealed record CommandLineLaunchRequest(
    IReadOnlyList<string> Paths)
{
    public static CommandLineLaunchRequest Empty { get; } = new([]);

    public bool HasPaths => Paths.Count > 0;
}

public sealed record CommandLineParseResult(
    CommandLineLaunchRequest Request,
    string? Error)
{
    public bool Success => Error is null;

    public static CommandLineParseResult Failure(string error) =>
        new(CommandLineLaunchRequest.Empty, error);
}
