using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VolleyStats.Models;
using VolleyStats.Services;
using VolleyStats.Views;

namespace VolleyStats.ViewModels;

public partial class PlayersPageViewModel : ObservableObject
{
    private readonly DatabaseService database;
    private bool isLoading;

    public ObservableCollection<Team> Teams { get; } = new();
    public ObservableCollection<Player> Players { get; } = new();

    [ObservableProperty] private Team? selectedTeam;
    [ObservableProperty] private Player? selectedPlayer;
    [ObservableProperty] private string newTeamName = "";
    [ObservableProperty] private string errorMessage = "";
    [ObservableProperty] private string teamErrorMessage = "";

    public PlayersPageViewModel(DatabaseService database) => this.database = database;

    public async Task LoadAsync()
    {
        try
        {
            await database.InitializeAsync();
            var selectedTeamId = SelectedTeam?.Id;
            isLoading = true;
            try
            {
                Teams.Clear();
                foreach (var team in await database.GetTeamsAsync()) Teams.Add(team);
                SelectedTeam = Teams.FirstOrDefault(team => team.Id == selectedTeamId) ?? Teams.FirstOrDefault();
            }
            finally { isLoading = false; }

            ErrorMessage = "";
            await LoadPlayersAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Az adatok betöltése nem sikerült: {ex.Message}";
        }
    }

    partial void OnSelectedTeamChanged(Team? value)
    {
        if (!isLoading) _ = LoadPlayersAsync();
    }

    partial void OnSelectedPlayerChanged(Player? value)
    {
        EditPlayerCommand.NotifyCanExecuteChanged();
        DeletePlayerCommand.NotifyCanExecuteChanged();
    }

    private async Task LoadPlayersAsync()
    {
        try
        {
            Players.Clear();
            SelectedPlayer = null;
            if (SelectedTeam is null) return;
            foreach (var player in await database.GetPlayersAsync(SelectedTeam.Id)) Players.Add(player);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"A játékosok betöltése nem sikerült: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task AddTeamAsync()
    {
        TeamErrorMessage = "";
        var name = NewTeamName.Trim();
        if (string.IsNullOrWhiteSpace(name)) { TeamErrorMessage = "Add meg a csapat nevét!"; return; }
        if (Teams.Any(team => string.Equals(team.Name, name, StringComparison.OrdinalIgnoreCase))) { TeamErrorMessage = "Ez a csapat már létezik!"; return; }

        try
        {
            var team = new Team { Name = name };
            await database.SaveAsync(team);
            Teams.Add(team);
            SelectedTeam = team;
            NewTeamName = "";
        }
        catch (Exception ex)
        {
            TeamErrorMessage = $"A csapat mentése nem sikerült: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task NewPlayerAsync()
    {
        ErrorMessage = "";
        if (SelectedTeam is null) 
        { 
            ErrorMessage = "Előbb válassz vagy hozz létre egy csapatot!"; 
            return; 
        }
        var newPlayer = new Player { TeamId = SelectedTeam.Id };
        await OpenProfileAsync(newPlayer);
    }

    private bool CanEditPlayer() => SelectedPlayer is not null;

    [RelayCommand(CanExecute = nameof(CanEditPlayer))]
    private Task EditPlayerAsync() => OpenProfileAsync(SelectedPlayer!);

    [RelayCommand(CanExecute = nameof(CanEditPlayer))]
    private async Task DeletePlayerAsync()
    {
        if (SelectedPlayer is null) return;
        var confirmed = await Shell.Current.DisplayAlert(
            "Játékos törlése",
            $"Biztosan törlöd őt: {SelectedPlayer.Name}?",
            "Törlés",
            "Mégse");
        if (!confirmed) return;

        try
        {
            await database.DeleteAsync(SelectedPlayer);
            ErrorMessage = "";
            await LoadPlayersAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"A játékos törlése nem sikerült: {ex.Message}";
        }
    }

    private static Task OpenProfileAsync(Player player) => Shell.Current.GoToAsync(
        nameof(PlayerProfilePage),
        new Dictionary<string, object> { ["Player"] = player });
}
