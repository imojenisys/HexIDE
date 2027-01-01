using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using R3;

namespace HexIDE.Tests.Utils;

/// <summary>What watches a property lets go of it again (#8553).</summary>
public class PropertyObservationTests
{
    private sealed class Source : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public int Listeners => PropertyChanged?.GetInvocationList().Length ?? 0;
        public int Number { get; private set; }

        public void Set(int number, string? name = nameof(Number))
        {
            Number = number;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    [Fact]
    public void A_subscription_that_ends_leaves_nothing_on_the_event()
    {
        var source = new Source();
        var heard = new List<int>();
        var first = source.ObservePropertyChanged(x => x.Number).Subscribe(heard.Add);
        var second = source.ObservePropertyChanged(x => x.Number, pushCurrentValueOnSubscribe: false).Subscribe(n => heard.Add(-n));
        source.Listeners.Should().Be(2);

        source.Set(1);
        source.Set(2, "Another");
        first.Dispose();
        source.Listeners.Should().Be(1);
        source.Set(3);
        second.Dispose();
        second.Dispose();
        source.Listeners.Should().Be(0);
        source.Set(4);

        heard.Should().Equal(0, 1, -1, -3);
    }

    [Fact]
    public void One_that_is_left_for_another_is_let_go()
    {
        Source one = new(), other = new();
        var which = new Subject<Source>();
        using var watched = which.Select(source => source.ObservePropertyChanged(x => x.Number)).Switch().Subscribe(_ => { });
        which.OnNext(one);
        which.OnNext(other);
        (one.Listeners, other.Listeners).Should().Be((0, 1));
    }

    [Fact]
    public void A_value_that_cant_be_read_doesnt_end_it()
    {
        var source = new Source();
        var heard = new List<string>();
        using var watched = source.ObservePropertyChanged(x => x.Number == 1 ? throw new InvalidOperationException("one") : x.Number.ToString(), true, "x.Number")
            .Subscribe(heard.Add, error => heard.Add(error.Message), _ => { });
        source.Set(1);
        source.Set(2);
        heard.Should().Equal("0", "one", "2");
    }

    /// <summary>R3 has functions of the same name, and a call with two properties, or from outside the namespace, would quietly be theirs.</summary>
    [Fact]
    public void Nobody_in_HexIDE_calls_R3s_own()
    {
        using var file = new PEReader(File.OpenRead(typeof(PropertyObservation).Assembly.Location));
        var metadata = file.GetMetadataReader();
        var called = metadata.MemberReferences.Select(metadata.GetMemberReference)
            .Where(member => member.Parent.Kind == HandleKind.TypeReference)
            .Select(member => (Type: metadata.GetTypeReference((TypeReferenceHandle)member.Parent), Name: metadata.GetString(member.Name)))
            .Where(member => metadata.GetString(member.Type.Namespace) == "R3")
            .Select(member => member.Name).Distinct().ToList();
        called.Should().Contain("Subscribe", "its calls are found");
        called.Should().NotContain(name => name.StartsWith("ObserveProperty", StringComparison.Ordinal));
    }
}
