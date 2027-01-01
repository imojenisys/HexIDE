using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using R3;

// Not in HexIDE.Utils, so that it's found without a using, and before R3's own of the same name: C# looks in the namespaces around the code first.
namespace HexIDE;

internal static class PropertyObservation
{
    /// <summary>
    /// The values of one property, the present one first. It stands in for R3's function of this name, which never lets go: when a subscription ends, it clears its
    /// handler and then takes nothing off the event (R3 1.3.1, the newest; its pull request 381 mends it). Whoever had listened stayed in memory for as long as what
    /// it listened to, two code windows with each run of a program (#8553).
    /// </summary>
    internal static Observable<TProperty> ObservePropertyChanged<T, TProperty>(this T value, Func<T, TProperty> propertySelector,
        bool pushCurrentValueOnSubscribe = true, [CallerArgumentExpression(nameof(propertySelector))] string? expr = null)
        where T : INotifyPropertyChanged
    {
        var name = expr![(expr!.LastIndexOf('.') + 1)..];
        return Observable.Create<TProperty>(observer =>
        {
            if (pushCurrentValueOnSubscribe)
                observer.OnNext(propertySelector(value));

            void Changed(object? sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName != name)
                    return;
                TProperty now;
                try
                {
                    now = propertySelector(value);
                }
                catch (Exception ex)
                {
                    observer.OnErrorResume(ex);
                    return;
                }
                observer.OnNext(now);
            }

            value.PropertyChanged += Changed;
            return Disposable.Create(() => value.PropertyChanged -= Changed);
        }, rawObserver: true);
    }
}
