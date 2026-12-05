using System.Windows;
using FileBox.ViewModels;

namespace FileBox.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        try
        {
            _viewModel.Save();
            DialogResult = true;
        }
        catch (Exception)
        {
            MessageBox.Show(
                this,
                "無法儲存設定。請確認目前帳戶可寫入設定檔與登錄機碼。",
                "設定儲存失敗",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
