using System.Windows;
using FileBox.Models;

namespace FileBox.Services;

public sealed record SendToFirstRunPromptResult(
    bool PromptWasShown,
    bool IsInstalled,
    Exception? InstallError);

public sealed class SendToFirstRunPromptService(
    ISettingsService settings,
    ISendToShortcutService shortcutService,
    IUserDialogService dialogs,
    ILogService log)
{
    private const string PromptMessage =
        "要在檔案總管的「傳送到」選單加入 FileBox 嗎？\n\n" +
        "安裝後可選取檔案，按右鍵 → 傳送到 → FileBox。";

    public SendToFirstRunPromptResult PromptIfNeeded(Window? shelf)
    {
        var owner = shelf?.IsVisible == true ? shelf : null;
        var installed = shortcutService.IsInstalled();
        if (settings.Current.SendToPromptShown)
        {
            return new SendToFirstRunPromptResult(
                PromptWasShown: false,
                IsInstalled: installed,
                InstallError: null);
        }

        var promptWasShown = false;
        Exception? installError = null;
        if (!installed)
        {
            promptWasShown = true;
            var result = dialogs.Show(
                owner,
                PromptMessage,
                "FileBox 右鍵選單",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.Yes);
            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    shortcutService.Install();
                    installed = true;
                }
                catch (Exception ex)
                {
                    installError = ex;
                    installed = false;
                }
            }
        }

        try
        {
            settings.Update(current => current.SendToPromptShown = true);
        }
        catch (Exception ex)
        {
            log.Error("儲存 SendTo 首次提示狀態", ex);
        }

        if (installError is not null)
        {
            installed = SafeIsInstalled();
        }

        return new SendToFirstRunPromptResult(
            promptWasShown,
            installed,
            installError);
    }

    private bool SafeIsInstalled()
    {
        try
        {
            return shortcutService.IsInstalled();
        }
        catch (Exception)
        {
            return false;
        }
    }
}
