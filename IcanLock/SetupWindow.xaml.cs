using System.Windows;
using System.Windows.Controls;
using IcanLock.Services;
using Microsoft.Win32;

namespace IcanLock;

public partial class SetupWindow : Window
{
    private List<StudioListItem> _all = new();

    public SetupWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadStudiosAsync();
    }

    private async Task LoadStudiosAsync()
    {
        try
        {
            _all = await App.Api.GetStudiosAsync();
            StudioList.ItemsSource = _all;
            StatusText.Text = $"Найдено {_all.Count} студий";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Ошибка загрузки: " + ex.Message;
            StatusText.Foreground = System.Windows.Media.Brushes.Red;
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var q = SearchBox.Text?.Trim().ToLowerInvariant() ?? "";
        if (string.IsNullOrEmpty(q))
        {
            StudioList.ItemsSource = _all;
            return;
        }
        StudioList.ItemsSource = _all.Where(s =>
            (s.Name ?? "").ToLowerInvariant().Contains(q) ||
            (s.City ?? "").ToLowerInvariant().Contains(q) ||
            s.Id.ToLowerInvariant().Contains(q)).ToList();
    }

    private void StudioList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ConfirmBtn.IsEnabled = StudioList.SelectedItem is not null;
    }

    private void ConfirmBtn_Click(object sender, RoutedEventArgs e)
    {
        if (StudioList.SelectedItem is not StudioListItem s) return;

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\ICAN");
            key!.SetValue("StudioId", s.Id);
            App.Config.Pc.StudioId = s.Id;
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось сохранить: " + ex.Message;
            StatusText.Foreground = System.Windows.Media.Brushes.Red;
            return;
        }

        DialogResult = true;
        Close();
    }
}
