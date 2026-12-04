using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VolleyStats.Models;
using VolleyStats.Services;

namespace VolleyStats.ViewModels;

public partial class MatchesPageViewModel : ObservableObject
{
    private readonly DatabaseService database;

    public ObservableCollection<Match> Matches { get; } = new();
    public IReadOnlyList<string> AvailableStatuses { get; } = ["Tervezett", "Lejátszott", "Elhalasztott"];

    [ObservableProperty] private Match? selectedMatch;
    [ObservableProperty] private string homeTeam = "";
    [ObservableProperty] private string awayTeam = "";
    [ObservableProperty] private DateTime matchDate = DateTime.Today;
    [ObservableProperty] private string location = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsScoreEnabled))]
    private string status = "Tervezett";
    [ObservableProperty] private string homeSetsWonText = "";
    [ObservableProperty] private string awaySetsWonText = "";
    [ObservableProperty] private string errorMessage = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsNotEditing))]
    private bool isEditing;

    public bool IsNotEditing => !IsEditing;
    public bool IsScoreEnabled => Status == "Lejátszott";

    public MatchesPageViewModel(DatabaseService database)
    {
        this.database = database;
    }

    partial void OnStatusChanged(string value)
    {
        if (value != "Lejátszott")
        {
            HomeSetsWonText = "";
            AwaySetsWonText = "";
        }
    }

    // Az OnAppearing ezt hívja. Hiba esetén false értékkel tér vissza,
    // ezért a hívó nem folytatja a sikeres betöltés utáni lépéseket.
    public async Task<bool> LoadAsync()
    {
        try
        {
            await database.InitializeAsync();
            var matches = await database.GetMatchesAsync();

            Matches.Clear();
            foreach (var match in matches)
            {
                Matches.Add(match);
            }

            ErrorMessage = "";
            return true;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"A mérkőzések betöltése nem sikerült: {ex.Message}";
            return false;
        }
    }

    [RelayCommand]
    private void NewMatch()
    {
        Cancel();
        IsEditing = true;
    }

    [RelayCommand]
    private void EditMatch()
    {
        if (SelectedMatch is null)
        {
            ErrorMessage = "Először válassz ki egy mérkőzést!";
            return;
        }

        HomeTeam = SelectedMatch.HomeTeam;
        AwayTeam = SelectedMatch.AwayTeam;
        MatchDate = SelectedMatch.Date;
        Location = SelectedMatch.Location;
        Status = SelectedMatch.Status;
        if (Status == "Lejátszott")
        {
            HomeSetsWonText = SelectedMatch.HomeSetsWon.ToString();
            AwaySetsWonText = SelectedMatch.AwaySetsWon.ToString();
        }
        else
        {
            HomeSetsWonText = "";
            AwaySetsWonText = "";
        }
        ErrorMessage = "";
        IsEditing = true;
    }

    [RelayCommand]
    private async Task SaveMatchAsync()
    {
        if (!TryReadForm(out var homeSets, out var awaySets))
        {
            return;
        }

        try
        {
            var match = SelectedMatch ?? new Match();
            match.HomeTeam = HomeTeam.Trim();
            match.AwayTeam = AwayTeam.Trim();
            match.Date = MatchDate;
            match.Location = Location.Trim();
            match.Status = Status;
            match.HomeSetsWon = homeSets;
            match.AwaySetsWon = awaySets;

            await database.SaveAsync(match);

            if (await LoadAsync())
            {
                Cancel();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"A mérkőzés mentése nem sikerült: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task DeleteMatchAsync()
    {
        if (SelectedMatch is null)
        {
            ErrorMessage = "Válassz ki egy törlendő mérkőzést!";
            return;
        }

        try
        {
            await database.DeleteAsync(SelectedMatch);

            if (await LoadAsync())
            {
                Cancel();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"A mérkőzés törlése nem sikerült: {ex.Message}";
        }
    }

    private bool TryReadForm(out int homeSets, out int awaySets)
    {
        homeSets = 0;
        awaySets = 0;

        if (string.IsNullOrWhiteSpace(HomeTeam) || string.IsNullOrWhiteSpace(AwayTeam)
            || string.IsNullOrWhiteSpace(Location))
        {
            ErrorMessage = "Minden mező kitöltése kötelező.";
            return false;
        }

        if (string.Equals(HomeTeam.Trim(), AwayTeam.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            ErrorMessage = "A két csapat nem lehet ugyanaz.";
            return false;
        }

        if (!IsScoreEnabled)
        {
            return true;
        }

        if (!int.TryParse(HomeSetsWonText, out homeSets)
            || !int.TryParse(AwaySetsWonText, out awaySets)
            || homeSets is < 0 or > 3
            || awaySets is < 0 or > 3)
        {
            ErrorMessage = "A szettarány 0 és 3 közötti egész szám legyen.";
            return false;
        }

        if (homeSets == awaySets || Math.Max(homeSets, awaySets) != 3)
        {
            ErrorMessage = "Lejátszott meccsnél az egyik csapatnak pontosan 3 szettet kell nyernie.";
            return false;
        }

        return true;
    }

    [RelayCommand]
    private void Cancel()
    {
        SelectedMatch = null;
        HomeTeam = "";
        AwayTeam = "";
        Location = "";
        HomeSetsWonText = "";
        AwaySetsWonText = "";
        MatchDate = DateTime.Today;
        Status = "Tervezett";
        ErrorMessage = "";
        IsEditing = false;
    }
}
