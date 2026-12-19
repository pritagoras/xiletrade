using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.LiveSearch;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Services;
using Xiletrade.Library.Shared.Collection;
using Xiletrade.Library.ViewModels.Main.Result;

namespace Xiletrade.Library.ViewModels.Live;

/// <summary>
/// Tab of a live search, in the custom search : its last results, listed as the results of a price check with the time
/// they appeared, and its controls above them (green dot, orange while paused, pause / resume and stop).
/// A click on the dot gives its criteria back to the custom search.
/// </summary>
/// <remarks>
/// One tab by number of live search, kept and updated with each state of the live searches
/// (<see cref="LiveSearchStateMessage"/>) : displayed while its live search is listening.
/// </remarks>
public sealed partial class LiveTabViewModel : ViewModelBase
{
    private readonly LiveSearchService _live;
    private readonly Action<LiveSearchCriteria> _restore;
    private LiveSearchCriteria _criteria;

    /// <summary>Number of its live search, from 1 to the maximum.</summary>
    public int Number { get; }

    /// <summary>Tabs of all the live searches, to switch between them.</summary>
    public IReadOnlyList<LiveTabViewModel> Siblings { get; internal set; }

    /// <summary>The live searches share one place in the tabs of the view : this one is displayed there.</summary>
    [ObservableProperty]
    private bool isInStrip;

    /// <summary>Header of that place, with the count of live searches when there are several.</summary>
    [ObservableProperty]
    private string header;

    /// <summary>Number and name, on its button to switch to it.</summary>
    [ObservableProperty]
    private string chipText;

    /// <summary>Its live search is listening : the tab is displayed.</summary>
    [ObservableProperty]
    private bool isActive;

    [ObservableProperty]
    private bool isSelected;

    /// <summary>Name of the preset or search text when it started, otherwise "Live" and its number.</summary>
    [ObservableProperty]
    private string label;

    [ObservableProperty]
    private string searchDetails = LiveSearchDetails.Unavailable;

    [ObservableProperty]
    private bool isPaused;

    [ObservableProperty]
    private bool isSavePresetOpen;

    [ObservableProperty]
    private string presetName = string.Empty;

    /// <summary>Last results, newest first.</summary>
    [ObservableProperty]
    private AsyncObservableCollection<ResultListItemViewModel> results;

    /// <summary>Page of the live search on the trade site, null while it is not listening.</summary>
    public string Url { get; private set; }

    /// <param name="restore">Criteria given back to the custom search.</param>
    internal LiveTabViewModel(LiveSearchService live, int number, Action<LiveSearchCriteria> restore)
    {
        _live = live;
        _restore = restore;
        Number = number;
        header = Resources.Resources.Main297_Live;
    }

    [RelayCommand]
    private void Select(object commandParameter) => IsSelected = true;

    /// <param name="info">Its live search, null : not listening.</param>
    internal void Update(LiveSearchInfo info)
    {
        _criteria = info?.Criteria;
        Url = info?.Url;
        Label = info?.Label;
        ChipText = info is null ? null : string.Concat(Number.ToString(), " · ", info.Label);
        if (info is not null && string.IsNullOrWhiteSpace(PresetName))
        {
            var title = info.SearchDetails?.Split('\n', 2)[0];
            PresetName = string.IsNullOrWhiteSpace(title) || title is "Sin detalle" or "Búsqueda"
                ? info.Label : title;
        }
        SearchDetails = info?.SearchDetails ?? LiveSearchDetails.Unavailable;
        IsPaused = info?.IsPaused ?? false;
        Results = info?.History;
        IsActive = info is not null;
    }

    [RelayCommand]
    private void TogglePause(object commandParameter) => _live.SetPaused(Number, !IsPaused);

    [RelayCommand]
    private void Stop(object commandParameter) => _live.Stop(Number);

    [RelayCommand]
    private void SavePreset(object commandParameter)
    {
        if (_live.SavePreset(Number, PresetName))
        {
            IsSavePresetOpen = false;
            PresetName = string.Empty;
        }
    }

    [RelayCommand]
    private void Restore(object commandParameter)
    {
        if (_criteria is not null)
        {
            _restore?.Invoke(_criteria);
        }
    }

    [RelayCommand]
    private async Task TravelToHideout(object commandParameter)
    {
        if (commandParameter is ResultListItemViewModel { Info: SaleInfo saleInfo } line
            && await _live.TravelToHideoutAsync(saleInfo.HideoutToken, Url))
        {
            line.IsVisited = true; // darker line : the travel was sent
        }
    }
}
