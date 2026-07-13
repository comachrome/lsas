using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using LightSteamAccountSwitcher.Core.Models;

namespace LightSteamAccountSwitcher.ViewModels;

public partial class SteamAccountViewModel : ObservableObject
{
    public SteamAccount Model { get; }

    public SteamAccountViewModel(SteamAccount model)
    {
        Model = model;
        RefreshFromModel();
    }

    public string AccountName => Model.AccountName;

    public string PersonaName => Model.PersonaName;

    public bool WantsOfflineMode => Model.WantsOfflineMode;

    [ObservableProperty]
    private ImageSource? _avatarSource;

    [ObservableProperty]
    private bool _isVacBanned;

    [ObservableProperty]
    private bool _isLimited;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private bool _isLoading = true;

    public void RefreshFromModel()
    {
        IsVacBanned = Model.IsVacBanned;
        IsLimited = Model.IsLimited;
        OnPropertyChanged(nameof(AccountName));
        OnPropertyChanged(nameof(PersonaName));
        
        LoadImageAsync(Model.AvatarUrl);
    }

    private void LoadImageAsync(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            AvatarSource = null;
            return;
        }

        if (path.StartsWith("http", StringComparison.OrdinalIgnoreCase) || path.StartsWith("pack://", StringComparison.OrdinalIgnoreCase))
        {
            AvatarSource = new BitmapImage(new Uri(path));
            return;
        }

        Task.Run(() =>
        {
            try
            {
                BitmapImage? bitmap = null;

                if (File.Exists(path))
                {
                    bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.UriSource = new Uri(path);
                    bitmap.EndInit();
                    bitmap.Freeze();
                }

                if (bitmap != null)
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        AvatarSource = bitmap;
                    });
                }
            }
            catch (Exception ex)
            {
                LightSteamAccountSwitcher.Core.Logger.Error($"Failed to load avatar from {path}: {ex.Message}");
            }
        });
    }
}