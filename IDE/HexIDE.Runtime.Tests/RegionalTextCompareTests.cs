using System.Globalization;
using System.Text;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 SP6 on Windows 10, #9151. The stored orders are the native and p-code measurements in
// docs/vb6-fidelity-oracle/the-text-order-in-44-user-locales.md, "One string set under every locale".
public class RegionalTextCompareTests : BaseVBTestFixture
{
    [Theory]
    [InlineData("Č", "Z", -1)]
    [InlineData("ł", "m", -1)]
    [InlineData("ą", "b", -1)]
    [InlineData("ğ", "h", -1)]
    [InlineData("ё", "я", -1)]
    [InlineData("Σ", "ς", 0)]
    public async Task The_six_reported_comparisons(string a, string b, int expected)
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        await Run($"Debug.Print StrComp(\"{a}\", \"{b}\", vbTextCompare)");
        AssertDebugLog([new Vb6Value(expected)]);
    }

    [Theory]
    [InlineData("en-GB", "Ł", "ł", true)]
    [InlineData("en-GB", "Č", "č", true)]
    [InlineData("en-GB", "Ё", "ё", true)]
    [InlineData("en-GB", "Σ", "σ", true)]
    [InlineData("en-GB", "Σ", "ς", true)]
    [InlineData("en-GB", "σ", "ς", true)]
    [InlineData("en-GB", "č", "c\u030c", true)]
    [InlineData("en-GB", "ё", "е\u0308", true)]
    [InlineData("en-GB", "ấ", "a\u0302\u0301", true)]
    [InlineData("en-GB", "a\u0301\u0323", "a\u0323\u0301", true)]
    [InlineData("vi-VN", "a\u0301\u0323", "a\u0323\u0301", false)]
    [InlineData("en-GB", "l", "ł", false)]
    [InlineData("en-GB", "c", "č", false)]
    [InlineData("en-GB", "е", "ё", false)]
    [InlineData("en-GB", "и", "й", false)]
    [InlineData("en-GB", "ı", "i", false)]
    [InlineData("en-GB", "ş", "ș", false)]
    [InlineData("en-GB", "ţ", "ț", false)]
    [InlineData("ro-RO", "ş", "ș", true)]
    [InlineData("ro-RO", "ţ", "ț", true)]
    [InlineData("en-GB", "´", "\u0301", false)]
    [InlineData("da-DK", "aa", "å", false)]
    [InlineData("cs-CZ", "ch", "Ch", true)]
    [InlineData("cs-CZ", "ch", "CH", true)]
    [InlineData("cs-CZ", "ch", "cH", false)]
    [InlineData("en-GB", "ch", "cH", true)]
    [InlineData("sq-AL", "xh", "Xh", false)]
    [InlineData("sq-AL", "Xh", "XH", true)]
    [InlineData("cy-GB", "þ", "th", true)]
    [InlineData("da-DK", "æ", "ae", false)]
    [InlineData("is-IS", "þ", "th", false)]
    [InlineData("hu-HU", "ddzs", "dzsdzs", true)]
    [InlineData("ro-RO", "șase", "şase", true)]
    [InlineData("ro-RO", "țară", "ţară", true)]
    [InlineData("cs-CZ", "Chodov", "chodov", true)]
    [InlineData("tr-TR", "irmak", "Irmak", true)]
    [InlineData("da-DK", "Aase", "aase", true)]
    [InlineData("vi-VN", "mạ", "Mạ", true)]
    public async Task Text_equality_agrees_for_StrComp_the_operator_Select_Case_and_keys(
        string region, string a, string b, bool equal)
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo(region));
        await Run($"""
            Option Compare Text
            Sub Main()
                Dim c As New Collection
                Debug.Print StrComp("{a}", "{b}", vbTextCompare) = 0
                Debug.Print "{a}" = "{b}"
                Select Case "{a}"
                    Case "{b}": Debug.Print True
                    Case Else: Debug.Print False
                End Select
                c.Add 1, "{a}"
                On Error Resume Next
                c.Add 2, "{b}"
                Debug.Print c("{b}")
            End Sub
            Main
            """);
        AssertDebugLog([new Vb6Value(equal), new Vb6Value(equal), new Vb6Value(equal), new Vb6Value(equal ? 1 : 2)]);
    }

    [Fact]
    public async Task Each_program_reads_its_own_region_including_one_without_a_rule()
    {
        const string program = """
            Option Compare Text
            Sub Main()
                Debug.Print "chata" < "hrad"
                Select Case "chata"
                    Case Is > "hrad": Debug.Print True
                    Case Else: Debug.Print False
                End Select
            End Sub
            Main
            """;
        using (VbLocale.Use(CultureInfo.GetCultureInfo("cs-CZ")))
            await Run(program);
        using (VbLocale.Use(CultureInfo.GetCultureInfo("de-DE")))
            await Run(program);
        AssertDebugLog([new Vb6Value(false), new Vb6Value(true), new Vb6Value(true), new Vb6Value(false)]);
    }

    [Fact]
    public async Task A_Collection_keeps_the_region_it_was_created_in()
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("ro-RO"));
        var keys = new VbCollection(NewDebuggable("").vb);
        await keys.CallAsync("Add", [new Vb6Value(1), new Vb6Value("ş")]);
        using (VbLocale.Use(CultureInfo.GetCultureInfo("en-GB")))
            keys.Default([new Vb6Value("ș")]).Value.Should().Be(1);
    }

    // #9151 leaves the TreeView on its existing en-GB word order and repertoire (#1086).
    [Fact]
    public void A_sorted_tree_keeps_its_existing_order_and_refusal()
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("sv-SE"));
        var nodes = new TreeNodes();
        var last = nodes.Add(text: "Zorn");
        var first = nodes.Add(text: "Åsa");
        nodes.Sorted = true;
        nodes.Roots.Should().Equal(first, last);
        first.Sorted = true;
        nodes.Add(first, 4, text: "Zorn");
        nodes.Add(first, 4, text: "Åsa");
        first.Child!.Text.Should().Be("Åsa");
        Action add = () => nodes.Add(first, 4, text: "Č");
        add.Should().Throw<NotImplementedException>();
    }

    [Fact]
    public void Each_measured_character_compares_and_hashes_as_its_parts()
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        var comparer = VbTextCompare.Comparer;
        foreach (var (first, last) in new[] { (0xc0, 0x24f), (0x370, 0x52f), (0x1e00, 0x1fff) })
            for (var code = first; code <= last; code++)
            {
                var text = ((char)code).ToString();
                var parts = text.Normalize(NormalizationForm.FormD);
                if (parts == text) continue;
                comparer.Compare(text, parts).Should().Be(0, $"U+{code:X4}");
                comparer.GetHashCode(text).Should().Be(comparer.GetHashCode(parts), $"U+{code:X4}");
            }
    }

    [Fact]
    public void Hungarian_doubles_repeat_the_whole_letter()
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("hu-HU"));
        foreach (var letter in new[] { "cs", "dz", "dzs", "gy", "ly", "ny", "sz", "ty", "zs" })
        {
            var doubled = letter[0] + letter;
            VbTextCompare.Compare(doubled, letter + letter).Should().Be(0, doubled);
            VbTextCompare.Comparer.GetHashCode(doubled).Should().Be(VbTextCompare.Comparer.GetHashCode(letter + letter));
        }
    }

    [Theory]
    [InlineData("bs-Latn-BA", "dud < džep < đak")]
    [InlineData("br-FR", "cz < ch < d")]
    [InlineData("nn-NO", "Zorn < Ädel < ære < Ærø < Öman < Øster < Århus < Aarhus")]
    [InlineData("fr-CA", "cote < côte < coté < côté")]
    [InlineData("pl-PL", "luty < Łódź < mama")]
    [InlineData("et-EE", "v\u0301 < w < va")]
    [InlineData("ro-RO", "şase = șase")]
    [InlineData("cs-CZ", "cH < c'h < c-h < h < ch < ch\u0301 < i")]
    [InlineData("cs-CZ", "c\u00adh < h < ch")]
    [InlineData("vi-VN", "gì < gi < gi\u0300")]
    [InlineData("en-GB", "n < № < ŋ < o")]
    [InlineData("en-GB", "t < ŧ < u")]
    [InlineData("en-GB", "¨ < ΅ < ¯ < ¿ < ˇ < ˘ < ˙ < ˛ < ˜ < ˝ < ΄ < ‘ < € < ₫ < +")]
    [InlineData("en-GB", "a < ª < á < à < ȧ < â < ä < ǎ < ă < ā < ã < å < ą < a\u0327 < a\u030b < ả < a\u031b < ạ < a\u0326")]
    [InlineData("en-GB", "á = \u0301a")]
    [InlineData("en-GB", "a\u0301\u0300 = ą < a\u0301\u0307 = a\u0327")]
    [InlineData("en-GB", "č- = c\u030c-")]
    [InlineData("cs-CZ", "ch < ch\u0301 < ch\u0300 < chb")]
    [InlineData("hu-HU", "ccs- = cscs-")]
    [InlineData("en-GB", "đ < ð < e < ə < f < ƒ < g < h < ħ < i < ı < l < ł < o < ø")]
    [InlineData("en-GB", "z < α < β < γ < δ < ε < ζ < η < θ < ι < κ < λ < μ < ν < ξ < ο < π < ρ < σ < τ < υ < φ < χ < ψ < ω < а < б < в < г < ғ < ґ < д < ђ < е < ә < є < ж < з < ѕ < и < і < ј < к < қ < л < љ < м < н < ң < һ < њ < о < ө < п < р < с < т < ћ < у < ү < ұ < ф < х < ц < ч < џ < ш < щ < ъ < ы < ь < э < ю < я < ѣ < ѳ < ѵ")]
    [InlineData("en-GB", "ám < ấm < Ase < Åse < cap < Capek < Čapek < cote < coté < côte < côté < Dvořák < Lodz < lodż < Łódź < Mátra < naive < naïve < Sime < Šime < Ștefan < x < x́ < Zadar < zebra < Žižka < αλφα < άλφα < βήτα < Ω < елка < ёлка < ель < жук < икона < йод < яблоко")]
    [InlineData("pl-PL", "Adam < Ądam < cud < czas < ćma < dom < ekran < ęsi < lato < Lodz < luty < Łódź < mama < noc < nos < ńo < oset < ósmy < swat < szyna < śnieg < zebra < zupa < źle < żaba")]
    [InlineData("cs-CZ", "cena < cHodov < citron < cukr < čaj < dort < Edita < Émile < ëx < hora < hrad < chata < Chodov = chodov < ihned < rok < ryba < Řím < sova < šaty < zima < zub < žena")]
    [InlineData("sk-SK", "anjel < auto < ändern < cena < čaj < hora < chata < ihla < okno < osem < ôsmy < ryba < sova < šaty < zima < žena")]
    [InlineData("hu-HU", "cél < cukor < csak < dal < duna < dzadzik < dzsem < gép < gumi < gyár < hosszo < hosszszó < hosszú < lakat < liba < lyuk < macska < nap < nulla < nyár < olaj < óra < őr < öröm < ősz < sor < sziget < szoba < tó < túró < tyúk < udvar < űr < üveg < zebra < zöld < zsák")]
    [InlineData("ro-RO", "apă < avion < ăsta < ânger < bani < iar < inel < în < sat < sută < șase = şase < tare < tuns < țară = ţară")]
    [InlineData("hr-HR", "cesta < čaj < ćup < dan < dud < džep < đak < lav < luk < ljeto < nos < nula < njega < sat < šal < zima < zub < žaba")]
    [InlineData("sl-SI", "cesta < čaj < ćup < dan < đak < sat < šal < śal < zima < žaba < źaba")]
    [InlineData("sq-AL", "cak < çaj < dem < dyl < dhe < elb < ëmbël < fik < gol < gjak < liqen < llamba < nuk < njeri < ruaj < rruga < sot < shi < tani < thi < xixë < xhep < Xhep < zog < zhurmë")]
    [InlineData("et-EE", "aed < sinine < šokolaad < zebra < žanr < tamm < uus < vana < wana < õun < ära < öö < ööb < ülo")]
    [InlineData("lv-LV", "acs < ābols < cits < čau < es < ēst < gads < ģimene < iela < yard < īss < jūra < kaķis < ķēde < labs < ļoti < nav < ņemt < sens < šis < ulva < ūdens < zivs < žurka")]
    [InlineData("lt-LT", "cukrus < čia < ęsa < ėsti < esu < į < ir < yra < iš < jau < sūnus < šuo < zebras < žmogus")]
    [InlineData("tr-TR", "cam < çam < dal < göl < ğöl < hava < irmak = Irmak < ırmak < İrmak < ok < öküz < su < şu < ulu < ütü < zor")]
    [InlineData("az-Latn-AZ", "cüt < çay < ev < əl < fil < göz < ğöz < hava < xala < ilan < ırmaq < kitab < qala < lalə < oğul < ördək < su < şam < ulu < üz")]
    [InlineData("sv-SE", "Mullen < Müller < Mytt < vit < wit < Über < yta < Zorn < ål < Åsa < Ädel < Öman < Østen")]
    [InlineData("da-DK", "aber < Anna < über < yde < Zorn < Ädel < ære < Ærø < Öman < Øster < Århus < Aarhus < Åse < Aase = aase")]
    [InlineData("is-IS", "afi < ást < bíll < dagur < ðe < eyja < él < fara < illur < ís < ostur < ósk < tá < upp < úti < yfir < ýsa < zeta < þú < æska < ör < øre")]
    [InlineData("es-ES", "cana < canto < caña < llama < luz < nube < nz < ñandú < oso")]
    [InlineData("cy-GB", "cwm < chwarae < da < ddoe < fy < ffa < gwyn < ngwyn < haul < lori < llan < pen < phen < rwyf < rhad < siop < tan < than < uchel")]
    [InlineData("mt-MT", "bieb < ċar < car < dar < fjur < ġar < gar < għar < hekk < ħobż < iva < xemx < żagħ < zokk")]
    [InlineData("mk-MK", "гон < дом < ѓон < кола < куќа < лав < ќерка")]
    [InlineData("ru-RU", "еда < ёлка < ель < игра < икона < йод < кот < ящик")]
    [InlineData("uk-UA", "гай < галя < ґанок < ива < іва < їжак < йод < мща < мьта < мюта < мяч")]
    [InlineData("vi-VN", "an < ăn < ân < ba < ca < cúc < cha < da < đa < em < êm < ga < gà < gì < gi < ho < kim < kha < ma < mà < mả < mã < má < mạ = Mạ < nam < nga < nha < ong < ông < ơn < pha < qua < quê < sa < ta < tu < tư < tha < tra")]
    [InlineData("fr-FR", "cote < côte < coté < côté < élève < élevé < pèche < pêche < péché")]
    public void Every_pair_in_the_measured_order(string region, string order) =>
        CheckPairs(region, order.Split(" < ").Select(group => group.Split(" = ")));

    public static IEnumerable<object[]> StoredRegions() =>
        Directory.EnumerateFiles(Path.Join(RepoTree.Root(), "corpus", "locale-sort"), "*.sbcs.txt")
            .Select(path => Path.GetFileName(path).Split('.')[0])
            .Where(region => region is not ("ja-JP" or "ko-KR" or "de-DE_phoneb" or "es-ES_tradnl"))
            .Select(region => new object[] { region });

    [Theory]
    [MemberData(nameof(StoredRegions))]
    public void Every_pair_in_the_stored_order(string region)
    {
        var path = Path.Join(RepoTree.Root(), "corpus", "locale-sort", region + ".sbcs.txt");
        var groups = File.ReadLines(path).Skip(1).Select(line => line.Split('\t').Where(InScope).ToArray()).ToArray();
        groups.SelectMany(g => g).Count(s => s[0] >= ' ').Should().Be(region switch
        {
            "cs-CZ" or "sk-SK" or "hu-HU" or "ro-RO" => 546,
            "vi-VN" => 538,
            _ => 547
        });
        CheckPairs(region, groups);

        bool InScope(string text)
        {
            // This gives #9151's 547 plus the 28 C0 controls. U+200C..F and U+2015 fall outside
            // its character list and keep the unmeasured fallback.
            if (text.Any(c => c is >= '\u0590' and <= '\u06ff' or >= '\u0e00' and <= '\u0e7f'
                or >= '\u200c' and <= '\u200f' or '\u2015' or '₪')) return false;
            return region switch
            {
                "cs-CZ" or "sk-SK" => text != "İ",
                "hu-HU" or "ro-RO" => text != "™",
                "vi-VN" => text is not ("R" or "r" or "Ñ" or "ñ") && char.GetUnicodeCategory(text[0]) != UnicodeCategory.NonSpacingMark,
                _ => true
            };
        }
    }

    private static void CheckPairs(string region, IEnumerable<string[]> groups)
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo(region));
        var comparer = VbTextCompare.Comparer;
        var words = groups.SelectMany((g, i) => g.Select(text => (Group: i, Text: text))).ToArray();
        var wrong = new List<string>();
        for (var i = 0; i < words.Length; i++)
            for (var j = i + 1; j < words.Length; j++)
            {
                var a = words[i].Text;
                var b = words[j].Text;
                var expected = words[i].Group.CompareTo(words[j].Group);
                var actual = comparer.Compare(a, b);
                if (actual != expected && wrong.Count < 10)
                    wrong.Add($"{a} vs {b}: expected {expected}, got {actual}");
                if (expected == 0 && comparer.GetHashCode(a) != comparer.GetHashCode(b) && wrong.Count < 10)
                    wrong.Add($"{a} and {b} hash differently");
            }
        wrong.Should().BeEmpty(region);
    }
}
