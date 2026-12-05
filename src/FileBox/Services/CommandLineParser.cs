using System.Text.Json;
using FileBox.Models;

namespace FileBox.Services;

public static class CommandLineParser
{
    public static CommandLineParseResult Parse(
        IReadOnlyList<string> args,
        Func<string, string>? manifestReader = null,
        Func<string, bool>? pathExists = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Count == 0)
        {
            return new CommandLineParseResult(
                CommandLineLaunchRequest.Empty,
                null);
        }

        manifestReader ??= File.ReadAllText;
        pathExists ??= path =>
            File.Exists(path) || Directory.Exists(path);
        var paths = new List<string>();
        var index = 0;

        while (index < args.Count)
        {
            var option = args[index];
            if (string.Equals(option, "--add", StringComparison.Ordinal))
            {
                index++;
                var added = 0;
                while (index < args.Count)
                {
                    if (string.Equals(args[index], "--", StringComparison.Ordinal))
                    {
                        index++;
                        while (index < args.Count)
                        {
                            paths.Add(args[index]);
                            added++;
                            index++;
                        }

                        break;
                    }

                    if (IsKnownOption(args[index]))
                    {
                        break;
                    }

                    if (args[index].StartsWith("--", StringComparison.Ordinal) &&
                        !pathExists(args[index]))
                    {
                        return CommandLineParseResult.Failure(
                            $"未知參數或無效路徑：{args[index]}");
                    }

                    paths.Add(args[index]);
                    added++;
                    index++;
                }

                if (added == 0)
                {
                    return CommandLineParseResult.Failure(
                        "--add 後面必須至少有一個檔案或資料夾路徑。");
                }

                continue;
            }

            if (string.Equals(option, "--manifest", StringComparison.Ordinal))
            {
                if (index + 1 >= args.Count ||
                    IsKnownOption(args[index + 1]) ||
                    string.Equals(args[index + 1], "--", StringComparison.Ordinal))
                {
                    return CommandLineParseResult.Failure(
                        "--manifest 後面必須有一個 JSON 檔案路徑。");
                }

                var manifestPath = args[index + 1];
                try
                {
                    var json = manifestReader(manifestPath);
                    var manifestPaths = ReadManifestPaths(json);
                    if (manifestPaths.Count == 0)
                    {
                        return CommandLineParseResult.Failure(
                            "manifest 未包含任何路徑。");
                    }

                    paths.AddRange(manifestPaths);
                }
                catch (Exception ex) when (
                    ex is JsonException or NotSupportedException)
                {
                    return CommandLineParseResult.Failure(
                        "manifest 格式無效；根節點必須是路徑字串陣列。");
                }
                catch (Exception ex) when (
                    ex is IOException or UnauthorizedAccessException or
                    ArgumentException or System.Security.SecurityException)
                {
                    return CommandLineParseResult.Failure(
                        "無法讀取 manifest 檔案。");
                }

                index += 2;
                continue;
            }

            return CommandLineParseResult.Failure(
                $"無法識別的參數：{option}");
        }

        return new CommandLineParseResult(
            new CommandLineLaunchRequest(paths),
            null);
    }

    private static bool IsKnownOption(string value)
    {
        return string.Equals(value, "--add", StringComparison.Ordinal) ||
               string.Equals(value, "--manifest", StringComparison.Ordinal);
    }

    private static List<string> ReadManifestPaths(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("manifest root must be an array.");
        }

        var paths = new List<string>();
        foreach (var element in document.RootElement.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.String)
            {
                throw new JsonException("manifest items must be strings.");
            }

            paths.Add(element.GetString() ?? string.Empty);
        }

        return paths;
    }
}
