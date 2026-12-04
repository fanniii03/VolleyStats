using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VolleyStats.Models;
using VolleyStats.Services;

namespace VolleyStats.ViewModels;

[QueryProperty(nameof(Player), "Player")]
public partial class PlayerProfilePageViewModel : ObservableObject
{
    private readonly DatabaseService database;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNewPlayer))]
    [NotifyPropertyChangedFor(nameof(IsExistingPlayer))]
    private Player? player;

    [ObservableProperty] private string errorMessage = "";

    public IReadOnlyList<string> AvailablePositions { get; } =
    [
        "Feladó",
        "Center",
        "Liberó",
        "Négyes ütő",
        "Kettes ütő"
    ];

    public bool IsNewPlayer => Player?.Id == 0;
    public bool IsExistingPlayer => Player is not null && Player.Id != 0;

    public PlayerProfilePageViewModel(DatabaseService database) => this.database = database;

    [RelayCommand]
    private async Task AddPlayerAsync()
    {
        if (!ValidatePlayer()) return;
        if (await HasDuplicateJerseyNumberAsync())
        {
            return;
        }
        try
        {
            await database.InsertPlayerAsync(Player!);
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Az új játékos mentése nem sikerült: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task UpdatePlayerAsync()
    {
        if (!ValidatePlayer())
        {
            return;
        }
        if (await HasDuplicateJerseyNumberAsync())
        {
            return;
        }
        try
        {
            await database.UpdatePlayerAsync(Player!);
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            ErrorMessage = $"A játékos módosítása nem sikerült: {ex.Message}";
        }
    }

    private bool ValidatePlayer()
    {
        if (Player is null)
        {

            ErrorMessage = "Nincs kiválasztott játékos.";
            return false;

        }
        if (Player.TeamId == 0)
        {
            ErrorMessage = "A játékoshoz csapat kiválasztása szükséges.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(Player.Name) || string.IsNullOrWhiteSpace(Player.Position))
        {
            ErrorMessage = "A név és a poszt kitöltése kötelező.";
            return false;
        }
        if (Player.JerseyNumber is null or < 0 or > 99)
        {
            ErrorMessage = "A mezszám 0 és 99 közötti egész szám legyen.";
            return false;
        }
        if (Player.HeightCm is null or < 100 or > 260 || Player.SpikeHeightCm is null or < 100 or > 400)
        {
            ErrorMessage = "Ellenőrizd a magasságokat (cm).";
            return false;
        }
        Player.Name = Player.Name.Trim();
        Player.Position = Player.Position.Trim();
        ErrorMessage = "";
        return true;
    }

    private async Task<bool> HasDuplicateJerseyNumberAsync()
    {
        if (Player?.JerseyNumber is not null && await database.PlayerNumberExistsAsync(Player.TeamId, Player.JerseyNumber.Value, Player.Id))
        {
            ErrorMessage = "Ez a mezszám már foglalt ebben a csapatban.";
            return true;
        }
        return false;
    }

    [RelayCommand]
    private async Task TakePhotoAsync()
    {
        if (Player is null) { ErrorMessage = "Nincs kiválasztott játékos."; return; }

        try
        {
            var permission = await Permissions.CheckStatusAsync<Permissions.Camera>();
            if (permission != PermissionStatus.Granted)
                permission = await Permissions.RequestAsync<Permissions.Camera>();
            if (permission != PermissionStatus.Granted)
            {
                ErrorMessage = "A kameraengedélyt a rendszer elutasította.";
                return;
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"A kameraengedély ellenőrzése sikertelen: {ex.Message}";
            return;
        }

        FileResult? photo;
        try
        {
            if (!MediaPicker.Default.IsCaptureSupported)
            {
                ErrorMessage = "Ezen az eszközön nem érhető el a kamera.";
                return;
            }
            photo = await MediaPicker.Default.CapturePhotoAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"A fénykép készítése sikertelen: {ex.Message}";
            return;
        }

        if (photo is null)
        {
            ErrorMessage = "A fényképezés megszakadt.";
            return;
        }

        try
        {
            var folder = Path.Combine(FileSystem.AppDataDirectory, "player-photos");
            Directory.CreateDirectory(folder);
            var fileName = $"player_{Player.Id}_{DateTime.UtcNow:yyyyMMddHHmmss}.jpg";
            var destinationPath = Path.Combine(folder, fileName);

            await using var input = await photo.OpenReadAsync();
            await using var output = File.Create(destinationPath);
            await input.CopyToAsync(output);

            Player.PhotoPath = destinationPath;
            ErrorMessage = "Profilkép elkészült. A játékos mentésekor kerül az adatbázisba.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"A fénykép mentése sikertelen: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ShareProfileAsync()
    {
        if (Player is null) return;
        var text = $"{Player.Name} – #{Player.JerseyNumber}\nPoszt: {Player.Position}\nMagasság: {Player.HeightCm} cm\nÜtőmagasság: {Player.SpikeHeightCm} cm";
        await Share.Default.RequestAsync(new ShareTextRequest { Title = "VolleyStats játékosprofil", Text = text });
    }
}
