using System;
using System.Collections.Specialized;
using Avalonia.Controls.Primitives;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// The item that a list or a combo box goes by while none is chosen (measured, #9060). An arrow chooses it, and a page key and a letter start from it. It's the item
/// chosen last, also after <c>ListIndex = -1</c>, and the first in a list that's just been filled.
/// </summary>
internal sealed class ListPlace
{
    private readonly SelectingItemsControl list;
    private int at;

    internal ListPlace(SelectingItemsControl list)
    {
        this.list = list;
        list.PropertyChanged += (_, change) =>
        {
            if (change.Property == SelectingItemsControl.SelectedIndexProperty && list.SelectedIndex >= 0)
                at = list.SelectedIndex;
        };
        // SelectedIndex follows after this. So it's still the old one here, and with an item chosen the place goes with it, or to the one before when
        // that item goes itself. With none chosen the place stays, and another item is there now.
        list.ItemsView.CollectionChanged += (_, change) =>
        {
            if (list.ItemCount == 0)
                at = 0;
            else if (change.Action == NotifyCollectionChangedAction.Remove && list.SelectedIndex >= 0 && change.OldStartingIndex <= at)
                at = Math.Max(0, at - 1);
        };
    }

    /// <summary>The item chosen, or else the one at the place. 0 in an empty list.</summary>
    internal int Now => Math.Clamp(list.SelectedIndex >= 0 ? list.SelectedIndex : at, 0, Math.Max(0, list.ItemCount - 1));

    /// <summary>What a letter looks on from. It's -1, before the first item, once a list has opened with none chosen (measured, #9060).</summary>
    internal int ForLetters => list.SelectedIndex >= 0 ? list.SelectedIndex : Math.Min(at, list.ItemCount - 1);

    /// <summary>Somebody has changed the text of a combo box, or opened its list, and this item begins with it. -1 where none does.</summary>
    internal void Set(int index) => at = index;
}
