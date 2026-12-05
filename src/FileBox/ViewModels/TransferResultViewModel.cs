using FileBox.Models;

namespace FileBox.ViewModels;

public sealed class TransferResultViewModel
{
    public TransferResultViewModel(TransferResult result, TransferMode mode)
    {
        DisplayName = GetName(result.Item.FullPath);
        if (result.Success)
        {
            OutcomeText = mode == TransferMode.Copy ? "複製成功" : "移動成功";
        }
        else if (result.Skipped)
        {
            OutcomeText = "已略過";
        }
        else if (result.WasCanceled)
        {
            OutcomeText = "已取消";
        }
        else
        {
            OutcomeText = "失敗";
        }

        Detail = result.Error ?? string.Empty;
        IsSuccess = result.Success;
        IsFailure = !result.Success && !result.Skipped && !result.WasCanceled;
    }

    public string DisplayName { get; }

    public string OutcomeText { get; }

    public string Detail { get; }

    public bool IsSuccess { get; }

    public bool IsFailure { get; }

    private static string GetName(string path)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return string.IsNullOrWhiteSpace(name) ? path : name;
    }
}
