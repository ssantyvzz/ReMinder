using System.ComponentModel;
using System.Windows.Data;

namespace ReMinder.ViewModels;

public sealed partial class MainViewModel
{
    private ListCollectionView? _cards;
    private int _filterIndex; // 0 all, 1 pending, 2 active, 3 paused
    private int _sortIndex;   // 0 next trigger, 1 name

    public ListCollectionView Cards => _cards ??= CreateCards();

    public int FilterIndex
    {
        get => _filterIndex;
        set { if (Set(ref _filterIndex, value)) Cards.Refresh(); }
    }

    public int SortIndex
    {
        get => _sortIndex;
        set { if (Set(ref _sortIndex, value)) ApplySort(Cards); }
    }

    private ListCollectionView CreateCards()
    {
        var view = new ListCollectionView(Reminders)
        {
            Filter = item => item is ReminderItemViewModel r && _filterIndex switch
            {
                1 => r.IsWaiting,
                2 => !r.IsPaused,
                3 => r.IsPaused,
                _ => true
            },
            IsLiveFiltering = true,
            IsLiveSorting = true
        };
        view.LiveFilteringProperties.Add(nameof(ReminderItemViewModel.IsWaiting));
        view.LiveFilteringProperties.Add(nameof(ReminderItemViewModel.IsPaused));
        view.LiveSortingProperties.Add(nameof(ReminderItemViewModel.SortKey));
        ApplySort(view);
        return view;
    }

    private void ApplySort(ListCollectionView view)
    {
        view.SortDescriptions.Clear();
        var property = _sortIndex == 1 ? nameof(ReminderItemViewModel.Name) : nameof(ReminderItemViewModel.SortKey);
        view.SortDescriptions.Add(new SortDescription(property, ListSortDirection.Ascending));
    }
}
