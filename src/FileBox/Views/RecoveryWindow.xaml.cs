using System.Windows;
using System.Windows.Input;
using FileBox.Models;

namespace FileBox.Views;

public enum RecoveryDialogChoice
{
    Close,
    Keep,
    Restore
}

public static class RecoveryDialogPolicy
{
    public static bool ShouldAcknowledgeKeep(
        RecoveryDialogChoice choice)
    {
        return choice == RecoveryDialogChoice.Keep;
    }
}

public partial class RecoveryWindow : Window
{
    public RecoveryWindow(IReadOnlyList<TransferRecoveryCandidate> candidates)
    {
        InitializeComponent();
        RecoveryItems.ItemsSource = candidates.Select(candidate =>
            new RecoveryDisplayItem(
                candidate.Journal.DestinationPath,
                BuildDetail(candidate))).ToArray();
        RestoreButton.IsEnabled = candidates.Any(candidate => candidate.CanRestore);
    }

    public RecoveryDialogChoice Choice { get; private set; } =
        RecoveryDialogChoice.Close;

    private void OnRestoreClick(object sender, RoutedEventArgs e)
    {
        Choice = RecoveryDialogChoice.Restore;
        DialogResult = true;
    }

    private void OnKeepClick(object sender, RoutedEventArgs e)
    {
        Choice = RecoveryDialogChoice.Keep;
        DialogResult = true;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Choice = RecoveryDialogChoice.Close;
            Close();
            e.Handled = true;
        }
    }

    private static string BuildDetail(TransferRecoveryCandidate candidate)
    {
        var lines = new List<string>();
        if (candidate.BackupExists)
        {
            lines.Add($"可還原備份：{string.Join("；", candidate.BackupArtifacts)}");
        }

        if (candidate.FailedArtifacts.Count > 0)
        {
            lines.Add($"失敗輸出：{string.Join("；", candidate.FailedArtifacts)}");
        }

        if (candidate.PartialArtifacts.Count > 0)
        {
            lines.Add($"部分輸出：{string.Join("；", candidate.PartialArtifacts)}");
        }

        return lines.Count == 0
            ? $"journal 階段：{candidate.Journal.Phase}"
            : string.Join(Environment.NewLine, lines);
    }

    private sealed record RecoveryDisplayItem(
        string DestinationPath,
        string Detail);
}
