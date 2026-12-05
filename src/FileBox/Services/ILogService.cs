namespace FileBox.Services;

public interface ILogService
{
    string LogPath { get; }

    void Info(string message);

    void Error(string context, Exception exception);
}
