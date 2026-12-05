using System.Windows;
using FileBox.Models;

namespace FileBox.Views;

public partial class ConflictWindow : Window
{
    public ConflictWindow(TransferConflict conflict)
    {
        InitializeComponent();
        SourceText.Text = conflict.SourcePath;
        DestinationText.Text = conflict.DestinationPath;
    }

    public TransferConflictDecision Decision { get; private set; } =
        TransferConflictDecision.Cancel;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SkipButton.Focus();
    }

    private void OnSkipClick(object sender, RoutedEventArgs e)
    {
        Decision = TransferConflictDecision.Skip;
        DialogResult = true;
    }

    private void OnOverwriteClick(object sender, RoutedEventArgs e)
    {
        Decision = TransferConflictDecision.Overwrite;
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Decision = TransferConflictDecision.Cancel;
        DialogResult = false;
    }
}
