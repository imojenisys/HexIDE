# VB6 grammar timings for the #8212 batch

The baseline is branch commit `c62effce8`. The initial four Debug builds were compared on WSL with .NET 11. The build after #8212 also contains the runtime's Set dispatch change. The build after #8300 adds the qualified Implements production. The final column adds the keyword changes and the qualified result initialization from #9310, which has no grammar change.

The largest tracked VB6 module under TestData was `IDE/HexIDE.Runtime.Integration.Tests/TestData/RichTextBox/handlers.frm` at 10,700 bytes. The generated module had 20,000 lines and 569,190 characters. It contained 100 procedures, each with two local declarations and 197 lines cycling through a string assignment with doubled quotes, integer addition, a single-line If with a Left$ call and a Call statement. The string-heavy lexer input was 999,900 characters.

The runtime used `SyntaxChecker.Run` and the language server used `VbDiagnosticsProvider.GetDiagnosticsAndTree`. The lexer measurements filled an ANTLR token stream. The probe loaded each build in a separate assembly load context and warmed the APIs before measuring. Succeeding rounds reversed the build order. Times are milliseconds per module or lexer pass. Parenthesized times are process CPU milliseconds.

## Final comparison

The first full LSP run found that a bare `DefLngLng` at module level had lost its missing-range diagnostic. Both grammars now check procedure scope after matching the keyword. `def-type-final` in the samples denotes an intermediate build that made the scope check a separate parser alternative. `def-type-late` is the finished build.

| Input and operation | Baseline | Finished build |
| --- | ---: | ---: |
| Runtime parse, saved form | 8.94 | 8.62 |
| LSP parse, saved form | 9.03 | 9.16 |
| Runtime parse, generated module | 2460.93 | 2363.44 |
| LSP parse, generated module | 1529.22 | 1523.67 |
| Runtime lexer, string-heavy input | 44.35 | 43.32 |
| LSP lexer, string-heavy input | 85.84 | 91.84 |

The saved form and lexer values are elapsed medians from the four-build comparison. The generated-module values are from a separate 14-round paired run. Its median paired elapsed change was −4.10% for the runtime and +1.09% for the LSP. In the four-build comparison, the finished keyword stage's paired elapsed change against the #8300 build was −4.21% and −5.58% on the saved form and −17.43% and −2.20% on the generated module, for the runtime and LSP respectively.

The four-build generated-module passes still had some stage ratios over 3%. A separate LSP comparison for #8300 gave a median paired elapsed change of −0.57% and a process CPU change of +1.77%. Repeating the experiment with two copies of the baseline gave −3.59% elapsed and +0.73% CPU. The unchanged #8212 stage was checked with the earlier hardware-counter runs below. The stage repeats and controls did not reproduce an attributable parse slowdown greater than 3%. The finished lexers also stayed below twice their baseline times.

The full LSP runs returned empty immediate diagnostic lists once for unfinished `For i` and once for `Do While`. The `HalfWrittenBlockTests` and `Vba7SyntaxTests` classes passed when isolated on the baseline, and the focused run passed on the finished grammar. Four fresh-process comparisons of the unfinished `For i` source returned two diagnostics every time. Baseline cold parses took 424.7–578.8 ms and the finished grammar took 385.5–864.6 ms. The editor fixture now follows the server's deferred analysis path when the two-second foreground budget expires and checks the same diagnostic lines, symbols and foldings.

## Comparison before restoring the module-level DefType diagnostic

| Input and operation | Baseline | After #8212 | After #8300 | Final |
| --- | ---: | ---: | ---: | ---: |
| Runtime parse, saved form | 16.48 | 16.77 | 16.94 | 16.76 |
| LSP parse, saved form | 14.82 | 15.06 | 14.42 | 15.04 |
| Runtime parse, generated module | 1657.84 | 1751.78 | 1667.12 | 1683.53 |
| LSP parse, generated module | 1613.01 | 1499.84 | 1565.71 | 1510.55 |
| Runtime lexer, string-heavy input | 97.82 | 98.52 | 103.63 | 115.77 |
| LSP lexer, string-heavy input | 155.31 | 154.34 | 145.34 | 156.03 |

The table uses the tightly interleaved saved-form runs and the final generated-module and lexer runs. The identical-baseline control still differed by 3.93% in the runtime's median paired saved-form ratio. The large-module batches had occasional elapsed increases above 3%, so the two reproducibility checks below repeated the affected stage comparisons with user-mode hardware counters.

For the saved form, the median paired elapsed increases for #8212, #8300 and #9149 were −0.15%, +0.24% and +0.30% in the runtime, and −0.20%, −0.34% and +1.29% in the language server.

| Generated-module stage confirmed with counters | Retired instructions | CPU cycles |
| --- | ---: | ---: |
| Runtime, #8212 versus baseline | −0.038% | −0.156% |
| LSP, #9149 versus the #8300 build | +0.301% | −0.050% |

The same-binary controls and repeated counter work put the isolated elapsed results above 3% within the observed timing variation. The final lexer medians stayed below twice their baseline.

## Timing samples

### Before restoring the module-level DefType diagnostic

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=14.42(14.29 cpu) bang-final=13.53(13.39 cpu) interface-final=12.28(12.12 cpu) keyword-calls=11.38(11.26 cpu)
runtime-real 2 keyword-calls=12.79(12.64 cpu) interface-final=14.35(14.23 cpu) bang-final=16.80(16.66 cpu) base=16.40(16.26 cpu)
runtime-real 3 base=17.41(17.13 cpu) bang-final=19.34(19.23 cpu) interface-final=21.57(21.44 cpu) keyword-calls=16.26(16.13 cpu)
runtime-real 4 keyword-calls=24.01(20.20 cpu) interface-final=23.47(23.33 cpu) bang-final=14.77(14.62 cpu) base=21.16(21.05 cpu)
runtime-real 5 base=21.21(20.99 cpu) bang-final=22.41(22.23 cpu) interface-final=17.45(17.16 cpu) keyword-calls=17.42(17.28 cpu)
runtime-real 6 keyword-calls=20.56(20.44 cpu) interface-final=19.63(19.52 cpu) bang-final=19.62(19.49 cpu) base=17.82(17.10 cpu)
runtime-real 7 base=24.08(23.93 cpu) bang-final=21.70(21.58 cpu) interface-final=15.45(15.34 cpu) keyword-calls=19.94(19.68 cpu)
runtime-real 8 keyword-calls=24.00(23.87 cpu) interface-final=17.22(17.09 cpu) bang-final=24.68(23.44 cpu) base=24.39(24.19 cpu)
runtime-real 9 base=29.54(29.18 cpu) bang-final=21.54(20.77 cpu) interface-final=22.73(22.37 cpu) keyword-calls=21.15(20.90 cpu)
runtime-real 10 keyword-calls=22.30(21.75 cpu) interface-final=20.09(19.87 cpu) bang-final=24.78(24.57 cpu) base=26.71(25.95 cpu)
lsp-real 1 base=25.29(25.29 cpu) bang-final=25.33(25.31 cpu) interface-final=20.95(20.95 cpu) keyword-calls=23.32(22.22 cpu)
lsp-real 2 keyword-calls=20.97(19.92 cpu) interface-final=29.65(26.95 cpu) bang-final=27.78(25.39 cpu) base=23.79(23.79 cpu)
lsp-real 3 base=18.45(17.77 cpu) bang-final=26.14(24.97 cpu) interface-final=28.42(27.06 cpu) keyword-calls=26.16(24.20 cpu)
lsp-real 4 keyword-calls=24.20(20.42 cpu) interface-final=26.79(26.50 cpu) bang-final=31.65(30.09 cpu) base=18.53(18.47 cpu)
lsp-real 5 base=27.63(24.88 cpu) bang-final=26.35(23.62 cpu) interface-final=25.36(23.48 cpu) keyword-calls=20.68(20.68 cpu)
lsp-real 6 keyword-calls=20.82(20.82 cpu) interface-final=22.83(22.51 cpu) bang-final=33.27(26.78 cpu) base=20.60(20.60 cpu)
lsp-real 7 base=23.89(23.89 cpu) bang-final=21.70(21.61 cpu) interface-final=17.14(17.14 cpu) keyword-calls=20.98(20.95 cpu)
lsp-real 8 keyword-calls=22.31(22.31 cpu) interface-final=18.54(18.54 cpu) bang-final=24.96(24.96 cpu) base=22.01(21.95 cpu)
lsp-real 9 base=22.71(22.71 cpu) bang-final=19.67(19.67 cpu) interface-final=19.83(19.83 cpu) keyword-calls=19.88(19.88 cpu)
lsp-real 10 keyword-calls=22.14(22.14 cpu) interface-final=19.55(19.55 cpu) bang-final=21.87(21.83 cpu) base=16.67(16.67 cpu)
runtime-generated 1 base=1631.90(1631.69 cpu) bang-final=1669.50(1669.50 cpu) interface-final=1665.86(1665.87 cpu) keyword-calls=1687.06(1687.01 cpu)
runtime-generated 2 keyword-calls=1594.64(1594.59 cpu) interface-final=1280.52(1280.36 cpu) bang-final=2342.93(2342.94 cpu) base=2196.67(2196.02 cpu)
runtime-generated 3 base=2564.78(2564.59 cpu) bang-final=2749.77(2749.73 cpu) interface-final=1870.16(1870.16 cpu) keyword-calls=1628.45(1623.14 cpu)
runtime-generated 4 keyword-calls=1501.78(1501.79 cpu) interface-final=1235.57(1235.59 cpu) bang-final=1031.85(1031.85 cpu) base=969.78(969.79 cpu)
runtime-generated 5 base=1255.54(1255.56 cpu) bang-final=1651.45(1651.44 cpu) interface-final=1671.31(1671.32 cpu) keyword-calls=1699.33(1699.32 cpu)
runtime-generated 6 keyword-calls=1681.27(1681.28 cpu) interface-final=1664.13(1664.06 cpu) bang-final=1725.49(1725.49 cpu) base=1665.26(1665.25 cpu)
runtime-generated 7 base=1647.11(1647.12 cpu) bang-final=1743.87(1743.89 cpu) interface-final=1650.00(1650.04 cpu) keyword-calls=1772.98(1772.98 cpu)
runtime-generated 8 keyword-calls=1634.57(1634.58 cpu) interface-final=1688.22(1688.21 cpu) bang-final=1801.10(1801.09 cpu) base=1650.42(1650.39 cpu)
runtime-generated 9 base=1679.95(1679.94 cpu) bang-final=1759.69(1759.67 cpu) interface-final=1678.28(1678.27 cpu) keyword-calls=1706.07(1706.06 cpu)
runtime-generated 10 keyword-calls=1685.79(1685.79 cpu) interface-final=1668.39(1668.38 cpu) bang-final=1795.09(1795.11 cpu) base=1692.53(1692.54 cpu)
lsp-generated 1 base=1825.73(1820.60 cpu) bang-final=1666.92(1666.60 cpu) interface-final=1609.39(1598.70 cpu) keyword-calls=1628.74(1624.21 cpu)
lsp-generated 2 keyword-calls=3401.88(3401.16 cpu) interface-final=2966.16(2959.70 cpu) bang-final=2553.59(2552.89 cpu) base=2440.81(2440.84 cpu)
lsp-generated 3 base=1619.68(1619.27 cpu) bang-final=1392.30(1392.33 cpu) interface-final=1322.46(1322.46 cpu) keyword-calls=1451.39(1451.41 cpu)
lsp-generated 4 keyword-calls=1200.73(1200.75 cpu) interface-final=1101.35(1101.36 cpu) bang-final=1236.60(1236.75 cpu) base=1606.35(1606.37 cpu)
lsp-generated 5 base=1814.86(1814.87 cpu) bang-final=2070.42(2070.42 cpu) interface-final=1592.73(1592.74 cpu) keyword-calls=1655.36(1655.32 cpu)
lsp-generated 6 keyword-calls=1585.00(1585.03 cpu) interface-final=1566.62(1566.65 cpu) bang-final=1614.03(1614.06 cpu) base=1579.18(1579.22 cpu)
lsp-generated 7 base=1551.23(1551.25 cpu) bang-final=1519.65(1519.66 cpu) interface-final=1564.80(1564.79 cpu) keyword-calls=1526.07(1526.08 cpu)
lsp-generated 8 keyword-calls=1470.47(1470.45 cpu) interface-final=1572.55(1572.55 cpu) bang-final=1480.02(1480.00 cpu) base=1491.85(1491.86 cpu)
lsp-generated 9 base=1474.27(1474.30 cpu) bang-final=1452.95(1452.96 cpu) interface-final=1251.96(1251.96 cpu) keyword-calls=1495.03(1495.04 cpu)
lsp-generated 10 keyword-calls=1332.84(1332.86 cpu) interface-final=1012.94(1012.95 cpu) bang-final=1082.97(1082.97 cpu) base=2119.48(2119.50 cpu)
runtime-lexer 1 base=118.12(118.12 cpu) bang-final=156.36(156.31 cpu) interface-final=117.87(117.83 cpu) keyword-calls=102.95(102.94 cpu)
runtime-lexer 2 keyword-calls=141.15(141.14 cpu) interface-final=117.18(117.16 cpu) bang-final=93.04(93.02 cpu) base=127.47(127.44 cpu)
runtime-lexer 3 base=110.05(110.05 cpu) bang-final=104.00(103.13 cpu) interface-final=124.73(124.73 cpu) keyword-calls=188.09(188.06 cpu)
runtime-lexer 4 keyword-calls=101.21(101.21 cpu) interface-final=101.27(101.28 cpu) bang-final=86.21(86.22 cpu) base=86.72(86.72 cpu)
runtime-lexer 5 base=78.96(78.95 cpu) bang-final=82.81(82.81 cpu) interface-final=99.94(99.93 cpu) keyword-calls=142.45(142.45 cpu)
runtime-lexer 6 keyword-calls=119.91(119.07 cpu) interface-final=86.44(86.44 cpu) bang-final=87.76(87.75 cpu) base=85.79(85.79 cpu)
runtime-lexer 7 base=87.95(87.95 cpu) bang-final=108.95(108.95 cpu) interface-final=106.00(106.00 cpu) keyword-calls=139.09(139.09 cpu)
runtime-lexer 8 keyword-calls=104.76(104.76 cpu) interface-final=107.18(107.18 cpu) bang-final=124.71(124.71 cpu) base=93.21(93.21 cpu)
runtime-lexer 9 base=102.44(102.44 cpu) bang-final=92.32(92.32 cpu) interface-final=86.28(86.28 cpu) keyword-calls=111.62(111.63 cpu)
runtime-lexer 10 keyword-calls=97.52(97.53 cpu) interface-final=96.77(96.77 cpu) bang-final=131.21(131.21 cpu) base=136.00(136.00 cpu)
lsp-lexer 1 base=153.58(153.58 cpu) bang-final=131.48(131.42 cpu) interface-final=138.49(138.48 cpu) keyword-calls=159.19(149.46 cpu)
lsp-lexer 2 keyword-calls=173.65(159.24 cpu) interface-final=129.24(128.07 cpu) bang-final=132.74(132.75 cpu) base=116.39(110.25 cpu)
lsp-lexer 3 base=144.72(136.97 cpu) bang-final=125.15(120.22 cpu) interface-final=126.02(126.00 cpu) keyword-calls=135.13(135.13 cpu)
lsp-lexer 4 keyword-calls=152.86(152.86 cpu) interface-final=159.70(159.70 cpu) bang-final=181.86(177.08 cpu) base=160.80(160.79 cpu)
lsp-lexer 5 base=146.82(146.82 cpu) bang-final=120.69(120.69 cpu) interface-final=152.18(152.18 cpu) keyword-calls=141.84(141.83 cpu)
lsp-lexer 6 keyword-calls=174.70(174.70 cpu) interface-final=207.52(207.51 cpu) bang-final=223.11(223.10 cpu) base=191.22(169.78 cpu)
lsp-lexer 7 base=185.98(185.97 cpu) bang-final=277.17(277.17 cpu) interface-final=257.28(257.28 cpu) keyword-calls=177.63(176.97 cpu)
lsp-lexer 8 keyword-calls=160.66(159.83 cpu) interface-final=155.78(155.77 cpu) bang-final=196.96(196.96 cpu) base=198.75(193.72 cpu)
lsp-lexer 9 base=111.09(111.09 cpu) bang-final=103.81(103.82 cpu) interface-final=95.73(95.18 cpu) keyword-calls=108.74(108.74 cpu)
lsp-lexer 10 keyword-calls=105.82(105.83 cpu) interface-final=134.33(134.33 cpu) bang-final=175.95(175.94 cpu) base=157.04(157.04 cpu)
```

### Identical baseline builds

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=24.35(24.16 cpu) base-control=21.25(21.13 cpu)
runtime-real 2 base-control=27.07(26.44 cpu) base=34.31(34.12 cpu)
runtime-real 3 base=30.96(30.75 cpu) base-control=30.78(30.47 cpu)
runtime-real 4 base-control=31.29(31.04 cpu) base=24.96(24.83 cpu)
runtime-real 5 base=26.79(26.62 cpu) base-control=28.34(28.19 cpu)
runtime-real 6 base-control=28.60(28.23 cpu) base=29.27(29.13 cpu)
runtime-real 7 base=28.59(28.47 cpu) base-control=35.08(34.82 cpu)
runtime-real 8 base-control=39.49(39.32 cpu) base=23.23(23.10 cpu)
runtime-real 9 base=25.07(24.93 cpu) base-control=29.74(29.53 cpu)
runtime-real 10 base-control=40.81(40.53 cpu) base=40.62(40.34 cpu)
lsp-real 1 base=25.70(25.70 cpu) base-control=20.77(20.77 cpu)
lsp-real 2 base-control=26.22(26.22 cpu) base=28.33(28.33 cpu)
lsp-real 3 base=28.34(28.34 cpu) base-control=26.75(26.74 cpu)
lsp-real 4 base-control=25.81(25.80 cpu) base=26.42(26.42 cpu)
lsp-real 5 base=15.51(15.51 cpu) base-control=14.80(14.81 cpu)
lsp-real 6 base-control=15.21(14.90 cpu) base=15.63(15.63 cpu)
lsp-real 7 base=15.87(15.87 cpu) base-control=15.63(15.63 cpu)
lsp-real 8 base-control=14.49(14.49 cpu) base=15.84(15.84 cpu)
lsp-real 9 base=16.69(16.69 cpu) base-control=14.13(14.13 cpu)
lsp-real 10 base-control=15.13(15.13 cpu) base=15.76(15.76 cpu)
```

### Interleaved saved-form comparison

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=12.25(12.12 cpu) bang-final=12.22(12.11 cpu) interface-final=12.30(12.15 cpu) keyword-calls=12.40(12.31 cpu)
runtime-real 2 keyword-calls=17.09(16.94 cpu) interface-final=17.60(17.48 cpu) bang-final=18.10(17.86 cpu) base=18.11(18.00 cpu)
runtime-real 3 base=16.09(16.04 cpu) bang-final=17.04(16.91 cpu) interface-final=15.43(15.27 cpu) keyword-calls=16.80(16.63 cpu)
runtime-real 4 keyword-calls=13.24(13.07 cpu) interface-final=13.47(13.34 cpu) bang-final=13.09(12.94 cpu) base=12.69(12.46 cpu)
runtime-real 5 base=16.35(16.24 cpu) bang-final=15.80(15.56 cpu) interface-final=16.73(16.59 cpu) keyword-calls=16.72(16.57 cpu)
runtime-real 6 keyword-calls=16.66(16.39 cpu) interface-final=17.15(17.00 cpu) bang-final=16.49(16.22 cpu) base=16.61(16.40 cpu)
runtime-real 7 base=17.56(17.43 cpu) bang-final=18.16(18.03 cpu) interface-final=18.07(17.96 cpu) keyword-calls=18.19(17.81 cpu)
runtime-real 8 keyword-calls=18.36(18.14 cpu) interface-final=17.77(17.76 cpu) bang-final=17.80(17.78 cpu) base=17.91(17.79 cpu)
lsp-real 1 base=15.23(15.25 cpu) bang-final=15.03(14.88 cpu) interface-final=14.29(14.31 cpu) keyword-calls=14.86(14.88 cpu)
lsp-real 2 keyword-calls=13.11(13.13 cpu) interface-final=12.38(12.54 cpu) bang-final=12.31(12.32 cpu) base=12.59(12.60 cpu)
lsp-real 3 base=15.48(15.59 cpu) bang-final=15.62(15.63 cpu) interface-final=14.55(14.57 cpu) keyword-calls=15.54(15.55 cpu)
lsp-real 4 keyword-calls=13.19(13.20 cpu) interface-final=13.97(13.99 cpu) bang-final=12.76(12.78 cpu) base=13.53(13.54 cpu)
lsp-real 5 base=13.12(13.13 cpu) bang-final=12.66(12.67 cpu) interface-final=12.87(12.79 cpu) keyword-calls=13.07(13.09 cpu)
lsp-real 6 keyword-calls=15.22(15.23 cpu) interface-final=15.39(15.40 cpu) bang-final=15.10(15.03 cpu) base=14.42(14.43 cpu)
lsp-real 7 base=17.58(17.69 cpu) bang-final=17.87(17.89 cpu) interface-final=17.46(17.47 cpu) keyword-calls=17.39(17.40 cpu)
lsp-real 8 keyword-calls=16.81(16.82 cpu) interface-final=16.64(16.65 cpu) bang-final=16.85(16.86 cpu) base=16.32(16.33 cpu)
```

### Interleaved identical baseline builds

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=16.79(16.83 cpu) base-control=17.81(17.69 cpu)
runtime-real 2 base-control=19.52(19.37 cpu) base=16.16(15.96 cpu)
runtime-real 3 base=18.41(18.20 cpu) base-control=17.00(16.82 cpu)
runtime-real 4 base-control=11.65(11.55 cpu) base=11.85(11.70 cpu)
runtime-real 5 base=10.28(10.19 cpu) base-control=10.15(10.05 cpu)
runtime-real 6 base-control=12.14(12.05 cpu) base=11.45(11.27 cpu)
runtime-real 7 base=9.17(9.07 cpu) base-control=9.51(9.41 cpu)
runtime-real 8 base-control=11.81(11.72 cpu) base=11.34(11.23 cpu)
lsp-real 1 base=20.90(20.92 cpu) base-control=22.39(22.50 cpu)
lsp-real 2 base-control=18.79(18.81 cpu) base=18.35(18.36 cpu)
lsp-real 3 base=22.96(21.81 cpu) base-control=21.56(21.55 cpu)
lsp-real 4 base-control=14.73(14.74 cpu) base=14.82(14.84 cpu)
lsp-real 5 base=19.57(19.59 cpu) base-control=19.70(19.71 cpu)
lsp-real 6 base-control=20.60(20.60 cpu) base=18.36(18.37 cpu)
lsp-real 7 base=20.25(20.26 cpu) base-control=20.87(20.88 cpu)
lsp-real 8 base-control=20.42(20.43 cpu) base=20.03(20.04 cpu)
```

## Earlier comparisons

These runs cover intermediate revisions and checks prompted by noisy results. Their head snapshots precede the final placement of the designer checks and the use of the existing keyword-call rule.

### Initial setup validation with the baseline only

```text
real=10700 chars, generated=569289 chars/20099 lines, lexer=999900 chars
runtime-real: 17.46, 17.78, 16.52, 11.78, 12.55, 11.03, 12.09
lsp-real: 11.36, 12.11, 11.22, 10.98, 11.32, 10.65, 11.44
runtime-generated: 1484.33, 1499.45, 2086.02, 1290.11, 1541.87, 2243.72, 1942.76
lsp-generated: 1913.28, 1406.75, 1458.72, 1494.68, 1343.43, 1274.51, 1356.99
runtime-lexer: 38.50, 36.48, 36.81, 35.66, 36.10, 35.86, 35.01
lsp-lexer: 86.61, 60.08, 62.45, 60.39, 61.96, 60.16, 65.34
```

### Initial four-build comparison

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=17.55 bang=18.81 interface=18.21 keywords=18.46
runtime-real 2 keywords=18.63 interface=16.88 bang=18.11 base=16.61
runtime-real 3 base=17.28 bang=18.74 interface=18.57 keywords=18.06
runtime-real 4 keywords=18.96 interface=18.23 bang=18.29 base=17.77
runtime-real 5 base=17.51 bang=17.64 interface=18.22 keywords=18.19
runtime-real 6 keywords=18.39 interface=18.20 bang=18.14 base=18.08
runtime-real 7 base=18.28 bang=18.39 interface=17.77 keywords=17.91
runtime-real 8 keywords=17.80 interface=18.38 bang=18.27 base=18.69
runtime-real 9 base=18.11 bang=18.50 interface=18.70 keywords=19.20
lsp-real 1 base=16.95 bang=16.62 interface=17.25 keywords=17.15
lsp-real 2 keywords=17.61 interface=16.50 bang=17.05 base=17.14
lsp-real 3 base=16.87 bang=16.78 interface=18.71 keywords=17.79
lsp-real 4 keywords=17.10 interface=17.00 bang=17.00 base=17.10
lsp-real 5 base=15.77 bang=17.41 interface=17.88 keywords=16.83
lsp-real 6 keywords=18.85 interface=17.29 bang=16.60 base=18.31
lsp-real 7 base=17.13 bang=18.15 interface=17.71 keywords=16.80
lsp-real 8 keywords=17.20 interface=17.06 bang=16.46 base=16.59
lsp-real 9 base=16.59 bang=16.88 interface=17.73 keywords=17.93
runtime-generated 1 base=1810.86 bang=1944.69 interface=1953.45 keywords=1809.46
runtime-generated 2 keywords=1836.08 interface=1783.06 bang=1780.75 base=1769.73
runtime-generated 3 base=1766.52 bang=1723.16 interface=1756.27 keywords=1723.02
runtime-generated 4 keywords=1772.72 interface=1751.60 bang=1771.68 base=1857.09
runtime-generated 5 base=1985.12 bang=2056.45 interface=2029.15 keywords=2342.17
runtime-generated 6 keywords=1873.64 interface=1611.85 bang=1751.95 base=1556.77
runtime-generated 7 base=1415.58 bang=1597.41 interface=1413.03 keywords=1688.02
runtime-generated 8 keywords=1672.96 interface=1644.58 bang=1611.06 base=1687.29
runtime-generated 9 base=1806.17 bang=1617.06 interface=1732.95 keywords=1617.40
lsp-generated 1 base=1669.00 bang=1652.39 interface=1677.74 keywords=1625.06
lsp-generated 2 keywords=1651.65 interface=1662.62 bang=1645.98 base=1606.98
lsp-generated 3 base=1605.26 bang=1628.47 interface=1677.02 keywords=1574.60
lsp-generated 4 keywords=1667.77 interface=1643.88 bang=1682.28 base=1611.62
lsp-generated 5 base=1635.18 bang=1632.12 interface=1670.84 keywords=1633.46
lsp-generated 6 keywords=1646.26 interface=1653.40 bang=1611.96 base=1620.67
lsp-generated 7 base=1631.91 bang=1637.37 interface=1601.32 keywords=1637.15
lsp-generated 8 keywords=1599.67 interface=1582.86 bang=1595.11 base=1606.97
lsp-generated 9 base=1639.01 bang=1603.47 interface=1595.87 keywords=1624.67
runtime-lexer 1 base=94.94 bang=78.97 interface=77.80 keywords=79.79
runtime-lexer 2 keywords=81.02 interface=77.45 bang=79.80 base=81.19
runtime-lexer 3 base=81.10 bang=78.59 interface=77.94 keywords=81.90
runtime-lexer 4 keywords=81.80 interface=80.39 bang=83.28 base=80.38
runtime-lexer 5 base=79.18 bang=79.15 interface=77.05 keywords=80.58
runtime-lexer 6 keywords=79.91 interface=76.57 bang=79.00 base=79.99
runtime-lexer 7 base=79.51 bang=78.99 interface=76.77 keywords=80.08
runtime-lexer 8 keywords=79.97 interface=75.79 bang=79.09 base=79.46
runtime-lexer 9 base=79.49 bang=77.68 interface=77.72 keywords=79.12
lsp-lexer 1 base=89.06 bang=91.52 interface=91.58 keywords=91.50
lsp-lexer 2 keywords=91.08 interface=92.17 bang=85.62 base=93.94
lsp-lexer 3 base=91.86 bang=81.20 interface=89.66 keywords=90.29
lsp-lexer 4 keywords=93.14 interface=94.07 bang=89.01 base=85.43
lsp-lexer 5 base=80.29 bang=88.31 interface=91.16 keywords=89.39
lsp-lexer 6 keywords=95.07 interface=93.06 bang=96.73 base=94.20
lsp-lexer 7 base=90.92 bang=92.18 interface=91.68 keywords=93.69
lsp-lexer 8 keywords=93.42 interface=91.53 bang=90.48 base=91.70
lsp-lexer 9 base=92.98 bang=92.50 interface=92.22 keywords=92.69
```

### Comparison after fixing LSP Set precedence

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=18.51 bang-final=17.89 interface-final=17.70 head=18.28
runtime-real 2 head=18.63 interface-final=18.74 bang-final=17.89 base=18.51
runtime-real 3 base=18.99 bang-final=18.86 interface-final=18.69 head=19.33
runtime-real 4 head=17.89 interface-final=17.85 bang-final=18.36 base=18.29
runtime-real 5 base=18.33 bang-final=18.85 interface-final=17.96 head=18.60
runtime-real 6 head=19.62 interface-final=18.29 bang-final=17.71 base=18.83
runtime-real 7 base=18.94 bang-final=18.57 interface-final=18.65 head=18.83
runtime-real 8 head=18.00 interface-final=17.84 bang-final=17.59 base=18.83
runtime-real 9 base=18.18 bang-final=19.12 interface-final=18.26 head=17.76
lsp-real 1 base=16.86 bang-final=16.62 interface-final=16.23 head=16.70
lsp-real 2 head=17.04 interface-final=17.11 bang-final=17.24 base=16.05
lsp-real 3 base=16.58 bang-final=16.31 interface-final=16.48 head=16.43
lsp-real 4 head=14.45 interface-final=14.32 bang-final=16.60 base=16.20
lsp-real 5 base=16.72 bang-final=15.44 interface-final=16.47 head=16.90
lsp-real 6 head=16.32 interface-final=16.41 bang-final=16.19 base=16.50
lsp-real 7 base=17.66 bang-final=16.84 interface-final=16.49 head=17.60
lsp-real 8 head=16.97 interface-final=16.68 bang-final=16.25 base=16.49
lsp-real 9 base=16.50 bang-final=17.18 interface-final=16.98 head=16.99
runtime-generated 1 base=2232.85 bang-final=3009.80 interface-final=2831.37 head=2905.50
runtime-generated 2 head=2849.32 interface-final=1766.28 bang-final=1726.50 base=2809.69
runtime-generated 3 base=2385.82 bang-final=2792.86 interface-final=2836.70 head=2403.73
runtime-generated 4 head=1745.56 interface-final=1718.06 bang-final=1759.70 base=1785.19
runtime-generated 5 base=1705.83 bang-final=1693.73 interface-final=1715.01 head=1490.93
runtime-generated 6 head=1785.08 interface-final=1732.34 bang-final=1745.13 base=1749.25
runtime-generated 7 base=1756.49 bang-final=1775.34 interface-final=1686.15 head=1763.61
runtime-generated 8 head=1794.87 interface-final=1498.06 bang-final=1647.00 base=1640.93
runtime-generated 9 base=1732.40 bang-final=1729.33 interface-final=1730.33 head=1768.48
lsp-generated 1 base=1703.78 bang-final=1698.23 interface-final=1763.53 head=1651.72
lsp-generated 2 head=1634.55 interface-final=1713.42 bang-final=1655.16 base=1978.83
lsp-generated 3 base=3113.21 bang-final=2729.11 interface-final=4138.85 head=3333.01
lsp-generated 4 head=3122.20 interface-final=3211.95 bang-final=2630.32 base=1682.55
lsp-generated 5 base=1643.55 bang-final=1582.99 interface-final=1538.13 head=1676.50
lsp-generated 6 head=1659.26 interface-final=1576.44 bang-final=1567.94 base=1429.00
lsp-generated 7 base=1612.46 bang-final=1612.09 interface-final=1626.96 head=1622.21
lsp-generated 8 head=1585.47 interface-final=2670.48 bang-final=2653.16 base=2720.06
lsp-generated 9 base=2640.01 bang-final=2735.98 interface-final=2764.82 head=2816.75
runtime-lexer 1 base=153.02 bang-final=146.71 interface-final=125.65 head=134.60
runtime-lexer 2 head=146.04 interface-final=96.35 bang-final=86.07 base=82.61
runtime-lexer 3 base=80.04 bang-final=79.53 interface-final=80.09 head=81.78
runtime-lexer 4 head=84.33 interface-final=83.96 bang-final=85.81 base=84.88
runtime-lexer 5 base=84.63 bang-final=82.11 interface-final=80.38 head=83.13
runtime-lexer 6 head=86.81 interface-final=80.08 bang-final=81.85 base=85.26
runtime-lexer 7 base=84.25 bang-final=80.34 interface-final=80.18 head=82.33
runtime-lexer 8 head=80.00 interface-final=86.17 bang-final=86.39 base=86.60
runtime-lexer 9 base=85.94 bang-final=84.75 interface-final=83.97 head=87.14
lsp-lexer 1 base=99.25 bang-final=96.42 interface-final=95.10 head=98.17
lsp-lexer 2 head=97.23 interface-final=96.62 bang-final=96.41 base=99.84
lsp-lexer 3 base=95.90 bang-final=92.46 interface-final=92.29 head=81.23
lsp-lexer 4 head=81.12 interface-final=86.69 bang-final=86.10 base=95.72
lsp-lexer 5 base=92.16 bang-final=97.60 interface-final=97.93 head=98.61
lsp-lexer 6 head=98.01 interface-final=96.49 bang-final=96.27 base=96.50
lsp-lexer 7 base=96.88 bang-final=96.37 interface-final=96.99 head=95.53
lsp-lexer 8 head=96.60 interface-final=96.15 bang-final=95.21 base=98.58
lsp-lexer 9 base=94.54 bang-final=94.58 interface-final=94.78 head=94.25
```

### Runtime generated-module repeat

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 interface-final=2583.60(2499.48 cpu) head=2504.28(2413.81 cpu)
runtime-generated 2 head=2655.69(2570.17 cpu) interface-final=2178.48(2163.82 cpu)
runtime-generated 3 interface-final=1910.06(1909.99 cpu) head=2038.30(2029.84 cpu)
runtime-generated 4 head=2086.44(2079.65 cpu) interface-final=1760.79(1760.73 cpu)
runtime-generated 5 interface-final=2180.64(2173.58 cpu) head=2138.55(2138.46 cpu)
runtime-generated 6 head=2331.76(2313.28 cpu) interface-final=1928.39(1914.93 cpu)
runtime-generated 7 interface-final=2053.33(2051.08 cpu) head=1760.32(1760.23 cpu)
runtime-generated 8 head=1810.03(1807.82 cpu) interface-final=1470.41(1470.29 cpu)
runtime-generated 9 interface-final=1887.24(1874.64 cpu) head=1602.54(1602.57 cpu)
```

### LSP generated-module repeat

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 bang-final=1972.78(1971.21 cpu) interface-final=2105.82(2097.89 cpu)
lsp-generated 2 interface-final=2690.67(2579.64 cpu) bang-final=2822.94(2660.30 cpu)
lsp-generated 3 bang-final=3177.64(3013.15 cpu) interface-final=4255.48(3978.39 cpu)
lsp-generated 4 interface-final=2443.09(2381.43 cpu) bang-final=2569.08(2518.82 cpu)
lsp-generated 5 bang-final=3240.87(2918.47 cpu) interface-final=1901.97(1897.39 cpu)
lsp-generated 6 interface-final=1829.61(1828.42 cpu) bang-final=2013.59(1998.95 cpu)
lsp-generated 7 bang-final=1825.67(1819.91 cpu) interface-final=1796.67(1796.19 cpu)
lsp-generated 8 interface-final=1900.56(1897.10 cpu) bang-final=1818.24(1818.21 cpu)
lsp-generated 9 bang-final=1836.19(1835.14 cpu) interface-final=1906.57(1903.04 cpu)
```

### Comparison after localizing the designer checks

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=13.80(13.50 cpu) bang-final=17.59(17.35 cpu) interface-final=14.87(14.57 cpu) head-final=17.33(17.08 cpu)
runtime-real 2 head-final=15.49(15.19 cpu) interface-final=17.63(17.28 cpu) bang-final=17.55(17.42 cpu) base=17.45(17.31 cpu)
runtime-real 3 base=17.75(17.43 cpu) bang-final=17.83(17.71 cpu) interface-final=16.04(15.91 cpu) head-final=13.11(13.00 cpu)
runtime-real 4 head-final=10.95(10.83 cpu) interface-final=9.69(9.58 cpu) bang-final=10.62(10.50 cpu) base=11.56(11.38 cpu)
runtime-real 5 base=11.25(11.14 cpu) bang-final=10.79(10.67 cpu) interface-final=9.74(9.62 cpu) head-final=10.75(10.61 cpu)
runtime-real 6 head-final=11.99(11.87 cpu) interface-final=19.94(19.59 cpu) bang-final=12.56(12.41 cpu) base=11.72(11.59 cpu)
runtime-real 7 base=11.03(10.91 cpu) bang-final=13.07(12.92 cpu) interface-final=10.06(9.91 cpu) head-final=10.17(10.05 cpu)
runtime-real 8 head-final=10.00(9.89 cpu) interface-final=10.77(10.64 cpu) bang-final=12.46(12.34 cpu) base=10.67(10.56 cpu)
runtime-real 9 base=9.92(9.80 cpu) bang-final=10.13(9.93 cpu) interface-final=9.45(9.35 cpu) head-final=9.91(9.74 cpu)
runtime-real 10 head-final=11.40(11.26 cpu) interface-final=10.26(10.15 cpu) bang-final=10.99(10.79 cpu) base=12.19(12.07 cpu)
lsp-real 1 base=13.98(13.97 cpu) bang-final=16.78(16.78 cpu) interface-final=15.69(15.69 cpu) head-final=12.52(12.52 cpu)
lsp-real 2 head-final=17.83(17.83 cpu) interface-final=12.95(12.96 cpu) bang-final=15.89(15.88 cpu) base=20.77(20.77 cpu)
lsp-real 3 base=13.35(13.36 cpu) bang-final=23.90(23.89 cpu) interface-final=15.10(15.10 cpu) head-final=20.73(20.49 cpu)
lsp-real 4 head-final=12.47(12.47 cpu) interface-final=17.15(17.13 cpu) bang-final=15.89(15.89 cpu) base=10.10(10.09 cpu)
lsp-real 5 base=10.87(10.88 cpu) bang-final=9.58(9.58 cpu) interface-final=15.61(15.61 cpu) head-final=11.91(11.91 cpu)
lsp-real 6 head-final=9.67(9.68 cpu) interface-final=11.83(11.83 cpu) bang-final=14.02(14.02 cpu) base=11.79(11.79 cpu)
lsp-real 7 base=12.08(12.08 cpu) bang-final=11.25(11.25 cpu) interface-final=12.31(12.31 cpu) head-final=12.64(12.64 cpu)
lsp-real 8 head-final=15.31(15.31 cpu) interface-final=10.45(10.45 cpu) bang-final=14.99(14.99 cpu) base=14.90(14.90 cpu)
lsp-real 9 base=16.22(16.22 cpu) bang-final=11.98(11.98 cpu) interface-final=10.11(10.11 cpu) head-final=10.06(10.07 cpu)
lsp-real 10 head-final=11.26(11.26 cpu) interface-final=8.25(8.25 cpu) bang-final=8.83(8.83 cpu) base=10.77(10.77 cpu)
runtime-generated 1 base=2705.90(2671.98 cpu) bang-final=1920.74(1920.55 cpu) interface-final=2240.36(2230.39 cpu) head-final=2397.35(2370.56 cpu)
runtime-generated 2 head-final=2418.92(2406.23 cpu) interface-final=2630.75(2567.29 cpu) bang-final=2466.95(2461.99 cpu) base=3329.22(2906.03 cpu)
runtime-generated 3 base=1671.07(1671.09 cpu) bang-final=1577.71(1577.73 cpu) interface-final=1647.39(1640.24 cpu) head-final=1728.26(1693.72 cpu)
runtime-generated 4 head-final=1562.61(1537.22 cpu) interface-final=1676.80(1657.10 cpu) bang-final=1875.53(1793.60 cpu) base=1807.95(1738.63 cpu)
runtime-generated 5 base=1760.89(1710.15 cpu) bang-final=1748.16(1711.19 cpu) interface-final=1753.90(1718.41 cpu) head-final=1989.22(1956.93 cpu)
runtime-generated 6 head-final=1903.22(1863.38 cpu) interface-final=1991.15(1988.27 cpu) bang-final=1655.96(1655.98 cpu) base=1532.79(1532.80 cpu)
runtime-generated 7 base=1661.06(1661.07 cpu) bang-final=1666.31(1666.31 cpu) interface-final=1641.86(1638.79 cpu) head-final=1722.73(1722.73 cpu)
runtime-generated 8 head-final=1716.71(1716.75 cpu) interface-final=1395.98(1395.97 cpu) bang-final=1508.14(1508.16 cpu) base=1748.96(1748.98 cpu)
runtime-generated 9 base=1673.05(1673.07 cpu) bang-final=1718.16(1718.16 cpu) interface-final=1658.74(1658.73 cpu) head-final=1697.86(1683.41 cpu)
runtime-generated 10 head-final=1732.44(1691.36 cpu) interface-final=1704.44(1651.22 cpu) bang-final=1800.39(1726.02 cpu) base=1566.03(1535.85 cpu)
lsp-generated 1 base=1604.05(1603.47 cpu) bang-final=1572.80(1570.32 cpu) interface-final=1564.63(1564.45 cpu) head-final=1615.25(1615.18 cpu)
lsp-generated 2 head-final=1517.80(1517.74 cpu) interface-final=1452.49(1452.40 cpu) bang-final=1559.53(1553.29 cpu) base=1561.57(1556.66 cpu)
lsp-generated 3 base=1585.00(1584.94 cpu) bang-final=1600.13(1600.13 cpu) interface-final=1559.44(1559.08 cpu) head-final=1553.39(1553.40 cpu)
lsp-generated 4 head-final=1537.52(1537.51 cpu) interface-final=1578.40(1578.42 cpu) bang-final=1582.65(1582.65 cpu) base=1515.86(1515.90 cpu)
lsp-generated 5 base=1585.42(1585.46 cpu) bang-final=1571.54(1571.56 cpu) interface-final=1562.84(1562.90 cpu) head-final=1688.21(1679.71 cpu)
lsp-generated 6 head-final=1558.51(1558.54 cpu) interface-final=1551.91(1551.93 cpu) bang-final=1774.31(1693.07 cpu) base=1870.89(1851.92 cpu)
lsp-generated 7 base=2110.56(2017.28 cpu) bang-final=2061.89(2038.32 cpu) interface-final=2129.15(2101.19 cpu) head-final=2054.34(2031.68 cpu)
lsp-generated 8 head-final=2151.40(2013.25 cpu) interface-final=1946.78(1918.21 cpu) bang-final=1611.10(1611.13 cpu) base=1571.76(1571.79 cpu)
lsp-generated 9 base=1363.01(1363.04 cpu) bang-final=1413.75(1418.28 cpu) interface-final=1476.72(1476.77 cpu) head-final=1385.52(1385.57 cpu)
lsp-generated 10 head-final=1133.68(1120.36 cpu) interface-final=1421.01(1421.05 cpu) bang-final=1139.73(1139.78 cpu) base=1492.86(1492.89 cpu)
runtime-lexer 1 base=74.47(74.47 cpu) bang-final=73.05(73.05 cpu) interface-final=63.85(63.85 cpu) head-final=75.15(75.15 cpu)
runtime-lexer 2 head-final=86.19(86.20 cpu) interface-final=68.04(68.04 cpu) bang-final=75.65(75.64 cpu) base=87.78(87.77 cpu)
runtime-lexer 3 base=75.50(75.50 cpu) bang-final=75.58(75.57 cpu) interface-final=80.27(80.27 cpu) head-final=83.10(83.10 cpu)
runtime-lexer 4 head-final=70.26(70.25 cpu) interface-final=72.83(72.83 cpu) bang-final=89.49(89.48 cpu) base=80.33(80.33 cpu)
runtime-lexer 5 base=79.16(79.16 cpu) bang-final=73.99(73.99 cpu) interface-final=70.85(70.86 cpu) head-final=75.61(75.28 cpu)
runtime-lexer 6 head-final=52.24(51.97 cpu) interface-final=52.27(52.27 cpu) bang-final=69.95(69.95 cpu) base=73.93(73.93 cpu)
runtime-lexer 7 base=68.01(68.01 cpu) bang-final=51.43(51.44 cpu) interface-final=46.91(46.91 cpu) head-final=68.45(68.45 cpu)
runtime-lexer 8 head-final=57.15(57.15 cpu) interface-final=48.30(48.31 cpu) bang-final=69.46(69.47 cpu) base=62.15(62.16 cpu)
runtime-lexer 9 base=61.64(61.64 cpu) bang-final=42.04(42.05 cpu) interface-final=48.57(48.57 cpu) head-final=60.96(60.96 cpu)
runtime-lexer 10 head-final=58.02(58.02 cpu) interface-final=52.85(52.86 cpu) bang-final=52.83(52.83 cpu) base=53.50(53.50 cpu)
lsp-lexer 1 base=88.92(88.89 cpu) bang-final=77.58(77.54 cpu) interface-final=63.36(63.34 cpu) head-final=72.18(72.17 cpu)
lsp-lexer 2 head-final=64.60(64.60 cpu) interface-final=95.56(95.54 cpu) bang-final=96.77(96.74 cpu) base=104.23(103.77 cpu)
lsp-lexer 3 base=112.28(112.26 cpu) bang-final=134.73(133.86 cpu) interface-final=107.28(107.24 cpu) head-final=94.35(94.03 cpu)
lsp-lexer 4 head-final=97.49(97.51 cpu) interface-final=102.31(102.04 cpu) bang-final=108.78(105.77 cpu) base=127.78(126.95 cpu)
lsp-lexer 5 base=131.12(130.99 cpu) bang-final=95.10(95.13 cpu) interface-final=84.93(84.94 cpu) head-final=90.06(90.08 cpu)
lsp-lexer 6 head-final=82.33(82.35 cpu) interface-final=71.67(71.68 cpu) bang-final=81.48(81.50 cpu) base=94.84(86.77 cpu)
lsp-lexer 7 base=89.19(89.20 cpu) bang-final=91.09(91.10 cpu) interface-final=87.92(87.93 cpu) head-final=85.17(85.17 cpu)
lsp-lexer 8 head-final=66.19(66.19 cpu) interface-final=64.59(64.59 cpu) bang-final=68.00(68.00 cpu) base=60.22(60.22 cpu)
lsp-lexer 9 base=65.14(65.14 cpu) bang-final=61.56(61.58 cpu) interface-final=61.29(61.28 cpu) head-final=75.60(75.60 cpu)
lsp-lexer 10 head-final=86.07(86.07 cpu) interface-final=86.25(86.25 cpu) bang-final=87.84(87.84 cpu) base=90.81(89.54 cpu)
```

An exploratory cold parse of the existing 100,000-term LSP test input took 6,753.0, 5,961.6, 6,836.4 and 10,979.0 ms across the baseline, #8212, #8300 and then-current head in that order. This was a single startup-sensitive run before the designer checks moved to their own rules. It was separate from the timed 20,000-line workload and the final comparison.

## Hardware counter runs

For each generated-module confirmation, the process ran three warm-up parses and five timed parses. The counters include process startup and warm-up. The order is baseline before change, then change before baseline. The two event rows give retired user-mode instructions and user-mode cycles.

### counters-runtime-1-base timings

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 base=3418.09(3416.43 cpu)
runtime-generated 2 base=2783.17(2782.67 cpu)
runtime-generated 3 base=2723.07(2722.51 cpu)
runtime-generated 4 base=2654.37(2653.16 cpu)
runtime-generated 5 base=2548.58(2547.85 cpu)
```

### counters-runtime-1-base counters

```text
# started on Thu Dec 31 13:43:39 2026

43478957515,,instructions:u,23894958610,100.00,,
48749718564,,cycles:u,23894958610,100.00,,
```

### counters-runtime-2-bang-final timings

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 bang-final=1972.20(1968.57 cpu)
runtime-generated 2 bang-final=2502.12(2500.04 cpu)
runtime-generated 3 bang-final=2797.20(2796.06 cpu)
runtime-generated 4 bang-final=2033.75(2030.90 cpu)
runtime-generated 5 bang-final=2007.83(2007.22 cpu)
```

### counters-runtime-2-bang-final counters

```text
# started on Thu Dec 31 13:44:03 2026

43438096027,,instructions:u,21920289317,100.00,,
48707466547,,cycles:u,21920289317,100.00,,
```

### counters-runtime-3-bang-final timings

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 bang-final=2345.30(2342.74 cpu)
runtime-generated 2 bang-final=2119.54(2117.40 cpu)
runtime-generated 3 bang-final=2370.31(2369.99 cpu)
runtime-generated 4 bang-final=3025.36(3025.24 cpu)
runtime-generated 5 bang-final=2907.95(2907.84 cpu)
```

### counters-runtime-3-bang-final counters

```text
# started on Thu Dec 31 13:44:25 2026

43487401655,,instructions:u,23046246369,100.00,,
49070719141,,cycles:u,23046246369,100.00,,
```

### counters-runtime-4-base timings

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 base=2923.03(2922.40 cpu)
runtime-generated 2 base=3246.37(3092.30 cpu)
runtime-generated 3 base=2926.70(2757.66 cpu)
runtime-generated 4 base=2480.55(2476.18 cpu)
runtime-generated 5 base=2581.38(2581.28 cpu)
```

### counters-runtime-4-base counters

```text
# started on Thu Dec 31 13:44:48 2026

43479394234,,instructions:u,23967459978,100.00,,
49181645211,,cycles:u,23967459978,100.00,,
```

### counters-lsp-5-interface-final timings

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 interface-final=2637.36(2635.32 cpu)
lsp-generated 2 interface-final=2536.85(2511.10 cpu)
lsp-generated 3 interface-final=2768.42(2758.50 cpu)
lsp-generated 4 interface-final=3413.34(3411.56 cpu)
lsp-generated 5 interface-final=4648.90(4634.82 cpu)
```

### counters-lsp-5-interface-final counters

```text
# started on Thu Dec 31 13:45:12 2026

41797279375,,instructions:u,27092784225,100.00,,
44953104600,,cycles:u,27092784225,100.00,,
```

### counters-lsp-6-keyword-calls timings

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 keyword-calls=2307.44(2297.36 cpu)
lsp-generated 2 keyword-calls=2579.34(2577.92 cpu)
lsp-generated 3 keyword-calls=2101.70(2094.43 cpu)
lsp-generated 4 keyword-calls=1796.83(1759.73 cpu)
lsp-generated 5 keyword-calls=1966.82(1939.44 cpu)
```

### counters-lsp-6-keyword-calls counters

```text
# started on Thu Dec 31 13:45:40 2026

41878244164,,instructions:u,26432044239,100.00,,
43136020255,,cycles:u,26432044239,100.00,,
```

### counters-lsp-7-keyword-calls timings

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 keyword-calls=2769.30(2764.15 cpu)
lsp-generated 2 keyword-calls=3136.79(3117.47 cpu)
lsp-generated 3 keyword-calls=2820.89(2743.47 cpu)
lsp-generated 4 keyword-calls=2955.82(2946.66 cpu)
lsp-generated 5 keyword-calls=2823.71(2820.16 cpu)
```

### counters-lsp-7-keyword-calls counters

```text
# started on Thu Dec 31 13:46:06 2026

41843107189,,instructions:u,24879432479,100.00,,
45458364823,,cycles:u,24879432479,100.00,,
```

### counters-lsp-8-interface-final timings

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 interface-final=2886.95(2880.13 cpu)
lsp-generated 2 interface-final=2978.49(2966.56 cpu)
lsp-generated 3 interface-final=2426.28(2420.18 cpu)
lsp-generated 4 interface-final=2785.00(2784.70 cpu)
lsp-generated 5 interface-final=2958.06(2915.59 cpu)
```

### counters-lsp-8-interface-final counters

```text
# started on Thu Dec 31 13:46:31 2026

41673160916,,instructions:u,26760002644,100.00,,
43685173175,,cycles:u,26760002644,100.00,,
```

## DefType scope check timing samples

Each group below preserves its recorded order.

### Intermediate procedure alternative, four builds

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=7.41(7.14 cpu) bang-final=7.33(5.94 cpu) interface-final=8.97(8.29 cpu) def-type-final=7.11(6.10 cpu)
runtime-real 2 def-type-final=8.12(6.74 cpu) interface-final=9.04(8.53 cpu) bang-final=8.50(6.58 cpu) base=7.11(6.42 cpu)
runtime-real 3 base=8.90(6.99 cpu) bang-final=9.62(8.12 cpu) interface-final=9.03(7.47 cpu) def-type-final=8.41(6.06 cpu)
runtime-real 4 def-type-final=10.17(8.65 cpu) interface-final=9.98(9.01 cpu) bang-final=10.70(9.53 cpu) base=9.63(7.67 cpu)
runtime-real 5 base=9.20(7.50 cpu) bang-final=8.62(7.51 cpu) interface-final=9.07(7.19 cpu) def-type-final=7.50(6.02 cpu)
runtime-real 6 def-type-final=10.60(8.96 cpu) interface-final=10.09(9.10 cpu) bang-final=10.30(9.61 cpu) base=10.71(9.65 cpu)
runtime-real 7 base=9.85(8.05 cpu) bang-final=8.98(7.06 cpu) interface-final=9.91(8.19 cpu) def-type-final=8.97(7.25 cpu)
runtime-real 8 def-type-final=8.24(6.66 cpu) interface-final=8.70(6.82 cpu) bang-final=9.77(8.94 cpu) base=7.88(5.69 cpu)
runtime-real 9 base=8.12(6.24 cpu) bang-final=7.67(5.96 cpu) interface-final=8.17(6.39 cpu) def-type-final=7.60(6.06 cpu)
runtime-real 10 def-type-final=6.59(4.99 cpu) interface-final=6.51(4.97 cpu) bang-final=6.48(5.20 cpu) base=6.04(5.10 cpu)
runtime-real 11 base=7.25(5.37 cpu) bang-final=6.96(5.39 cpu) interface-final=7.30(5.63 cpu) def-type-final=6.75(5.31 cpu)
runtime-real 12 def-type-final=8.22(5.68 cpu) interface-final=7.96(6.08 cpu) bang-final=7.50(6.12 cpu) base=7.84(5.64 cpu)
lsp-real 1 base=7.70(7.82 cpu) bang-final=7.78(7.86 cpu) interface-final=8.48(8.55 cpu) def-type-final=8.60(8.88 cpu)
lsp-real 2 def-type-final=11.18(11.17 cpu) interface-final=10.23(10.31 cpu) bang-final=9.31(9.40 cpu) base=9.23(9.31 cpu)
lsp-real 3 base=7.83(7.79 cpu) bang-final=8.70(8.71 cpu) interface-final=7.68(7.69 cpu) def-type-final=7.75(7.76 cpu)
lsp-real 4 def-type-final=8.28(8.29 cpu) interface-final=8.51(8.52 cpu) bang-final=8.72(8.73 cpu) base=8.81(8.73 cpu)
lsp-real 5 base=9.35(9.35 cpu) bang-final=10.34(10.36 cpu) interface-final=10.87(10.86 cpu) def-type-final=10.41(10.04 cpu)
lsp-real 6 def-type-final=16.49(15.08 cpu) interface-final=15.80(15.02 cpu) bang-final=14.33(13.91 cpu) base=13.50(13.13 cpu)
lsp-real 7 base=10.42(10.43 cpu) bang-final=10.35(10.42 cpu) interface-final=10.97(10.18 cpu) def-type-final=11.25(10.57 cpu)
lsp-real 8 def-type-final=6.74(6.75 cpu) interface-final=7.42(7.43 cpu) bang-final=7.51(7.51 cpu) base=7.15(7.16 cpu)
lsp-real 9 base=6.04(6.20 cpu) bang-final=6.79(6.84 cpu) interface-final=7.33(7.34 cpu) def-type-final=7.02(7.03 cpu)
lsp-real 10 def-type-final=6.28(6.29 cpu) interface-final=6.59(6.60 cpu) bang-final=6.85(6.86 cpu) base=6.15(6.16 cpu)
lsp-real 11 base=6.66(6.67 cpu) bang-final=7.32(7.33 cpu) interface-final=7.80(7.85 cpu) def-type-final=7.68(7.69 cpu)
lsp-real 12 def-type-final=8.27(8.28 cpu) interface-final=8.50(8.51 cpu) bang-final=7.95(7.97 cpu) base=7.98(7.99 cpu)
runtime-generated 1 base=813.36(810.87 cpu) bang-final=1104.45(1179.38 cpu) interface-final=852.13(849.18 cpu) def-type-final=1510.36(1646.93 cpu)
runtime-generated 2 def-type-final=970.02(964.37 cpu) interface-final=1720.47(1848.47 cpu) bang-final=1488.11(1487.96 cpu) base=1936.19(2189.29 cpu)
runtime-generated 3 base=1149.90(1139.57 cpu) bang-final=2243.29(2541.26 cpu) interface-final=1679.11(1676.41 cpu) def-type-final=2527.44(2765.46 cpu)
runtime-generated 4 def-type-final=1351.77(1349.09 cpu) interface-final=2520.83(2818.76 cpu) bang-final=1350.23(1348.62 cpu) base=2120.08(2390.92 cpu)
runtime-generated 5 base=1854.89(1848.36 cpu) bang-final=2926.75(2984.10 cpu) interface-final=1780.07(1622.14 cpu) def-type-final=1807.96(1883.15 cpu)
runtime-generated 6 def-type-final=1361.61(1339.06 cpu) interface-final=1419.22(1627.96 cpu) bang-final=968.80(966.71 cpu) base=1016.05(1155.77 cpu)
runtime-generated 7 base=651.91(648.80 cpu) bang-final=963.67(1071.77 cpu) interface-final=822.56(821.06 cpu) def-type-final=948.90(1045.95 cpu)
runtime-generated 8 def-type-final=661.03(661.18 cpu) interface-final=1040.05(1189.00 cpu) bang-final=878.91(878.96 cpu) base=865.82(965.28 cpu)
runtime-generated 9 base=668.61(666.72 cpu) bang-final=941.12(1002.47 cpu) interface-final=718.20(714.84 cpu) def-type-final=1026.55(1153.87 cpu)
runtime-generated 10 def-type-final=777.62(775.72 cpu) interface-final=924.45(993.98 cpu) bang-final=756.20(753.71 cpu) base=840.83(922.80 cpu)
runtime-generated 11 base=702.47(702.24 cpu) bang-final=878.39(951.27 cpu) interface-final=803.96(801.38 cpu) def-type-final=923.19(1012.18 cpu)
runtime-generated 12 def-type-final=648.67(648.40 cpu) interface-final=872.58(943.81 cpu) bang-final=713.63(711.03 cpu) base=1158.21(1277.94 cpu)
lsp-generated 1 base=872.14(925.74 cpu) bang-final=1057.20(1090.13 cpu) interface-final=1122.74(1122.70 cpu) def-type-final=995.03(1172.74 cpu)
lsp-generated 2 def-type-final=819.42(819.20 cpu) interface-final=1417.25(1568.07 cpu) bang-final=874.39(873.77 cpu) base=1162.86(1316.17 cpu)
lsp-generated 3 base=671.51(671.04 cpu) bang-final=822.90(918.12 cpu) interface-final=663.14(662.98 cpu) def-type-final=827.18(931.99 cpu)
lsp-generated 4 def-type-final=707.47(707.47 cpu) interface-final=948.68(1049.10 cpu) bang-final=733.12(733.24 cpu) base=789.76(890.75 cpu)
lsp-generated 5 base=751.64(751.55 cpu) bang-final=1194.37(1280.02 cpu) interface-final=893.19(893.18 cpu) def-type-final=1222.46(1312.37 cpu)
lsp-generated 6 def-type-final=975.93(975.92 cpu) interface-final=1334.72(1440.64 cpu) bang-final=1135.52(1135.52 cpu) base=1316.37(1515.29 cpu)
lsp-generated 7 base=1201.21(1197.02 cpu) bang-final=1496.54(1596.92 cpu) interface-final=1192.35(1191.94 cpu) def-type-final=1384.87(1582.47 cpu)
lsp-generated 8 def-type-final=1136.55(1136.20 cpu) interface-final=1469.27(1574.06 cpu) bang-final=1166.96(1166.72 cpu) base=1325.91(1508.92 cpu)
lsp-generated 9 base=1122.47(1122.10 cpu) bang-final=1315.98(1458.44 cpu) interface-final=1099.58(1099.48 cpu) def-type-final=1215.29(1287.74 cpu)
lsp-generated 10 def-type-final=821.16(821.21 cpu) interface-final=1386.59(1466.82 cpu) bang-final=974.58(974.60 cpu) base=1483.87(1623.85 cpu)
lsp-generated 11 base=852.20(852.16 cpu) bang-final=1498.09(1634.39 cpu) interface-final=1203.93(1203.88 cpu) def-type-final=1409.73(1518.59 cpu)
lsp-generated 12 def-type-final=959.14(958.97 cpu) interface-final=1216.39(1349.52 cpu) bang-final=847.94(847.93 cpu) base=1144.69(1297.08 cpu)
runtime-lexer 1 base=42.20(43.98 cpu) bang-final=36.79(37.76 cpu) interface-final=54.46(58.93 cpu) def-type-final=36.02(41.70 cpu)
runtime-lexer 2 def-type-final=40.18(45.86 cpu) interface-final=32.58(35.53 cpu) bang-final=31.05(31.24 cpu) base=25.21(25.25 cpu)
runtime-lexer 3 base=39.24(44.29 cpu) bang-final=30.17(33.33 cpu) interface-final=28.02(28.09 cpu) def-type-final=27.54(27.55 cpu)
runtime-lexer 4 def-type-final=40.53(45.54 cpu) interface-final=31.37(33.27 cpu) bang-final=29.89(30.15 cpu) base=23.72(23.67 cpu)
runtime-lexer 5 base=52.07(60.02 cpu) bang-final=39.10(45.10 cpu) interface-final=38.22(37.72 cpu) def-type-final=31.30(31.34 cpu)
runtime-lexer 6 def-type-final=49.38(54.11 cpu) interface-final=35.26(39.04 cpu) bang-final=34.80(34.81 cpu) base=32.06(32.02 cpu)
runtime-lexer 7 base=53.37(61.44 cpu) bang-final=49.99(55.59 cpu) interface-final=46.73(47.41 cpu) def-type-final=34.20(34.21 cpu)
runtime-lexer 8 def-type-final=39.49(42.35 cpu) interface-final=34.88(39.68 cpu) bang-final=51.13(54.30 cpu) base=34.08(35.48 cpu)
runtime-lexer 9 base=50.45(58.84 cpu) bang-final=55.77(61.93 cpu) interface-final=54.88(55.68 cpu) def-type-final=43.54(43.55 cpu)
runtime-lexer 10 def-type-final=36.47(44.04 cpu) interface-final=34.47(40.60 cpu) bang-final=37.04(37.05 cpu) base=31.01(31.02 cpu)
runtime-lexer 11 base=40.60(46.32 cpu) bang-final=33.84(38.70 cpu) interface-final=44.64(46.24 cpu) def-type-final=30.85(30.86 cpu)
runtime-lexer 12 def-type-final=46.59(54.40 cpu) interface-final=39.59(42.20 cpu) bang-final=47.65(50.66 cpu) base=34.30(36.58 cpu)
lsp-lexer 1 base=130.78(128.40 cpu) bang-final=124.71(128.83 cpu) interface-final=163.45(156.53 cpu) def-type-final=111.19(104.77 cpu)
lsp-lexer 2 def-type-final=111.15(104.44 cpu) interface-final=119.97(113.24 cpu) bang-final=113.55(115.42 cpu) base=131.02(145.97 cpu)
lsp-lexer 3 base=72.26(72.27 cpu) bang-final=82.63(84.52 cpu) interface-final=94.64(100.80 cpu) def-type-final=92.12(106.69 cpu)
lsp-lexer 4 def-type-final=71.75(78.02 cpu) interface-final=91.16(97.42 cpu) bang-final=87.51(92.86 cpu) base=82.82(92.30 cpu)
lsp-lexer 5 base=142.32(135.38 cpu) bang-final=91.32(109.36 cpu) interface-final=93.86(99.36 cpu) def-type-final=136.22(128.55 cpu)
lsp-lexer 6 def-type-final=142.79(150.22 cpu) interface-final=94.54(102.02 cpu) bang-final=106.29(106.85 cpu) base=67.13(67.16 cpu)
lsp-lexer 7 base=144.39(144.16 cpu) bang-final=125.63(145.09 cpu) interface-final=140.59(163.66 cpu) def-type-final=108.20(108.19 cpu)
lsp-lexer 8 def-type-final=70.38(72.43 cpu) interface-final=72.67(79.01 cpu) bang-final=91.80(91.33 cpu) base=73.10(79.06 cpu)
lsp-lexer 9 base=58.18(67.71 cpu) bang-final=54.09(58.49 cpu) interface-final=62.58(63.09 cpu) def-type-final=51.38(51.39 cpu)
lsp-lexer 10 def-type-final=62.32(75.88 cpu) interface-final=62.05(68.22 cpu) bang-final=64.86(65.31 cpu) base=59.49(59.50 cpu)
lsp-lexer 11 base=52.92(59.98 cpu) bang-final=51.23(55.40 cpu) interface-final=52.89(53.27 cpu) def-type-final=49.88(49.88 cpu)
lsp-lexer 12 def-type-final=59.54(66.46 cpu) interface-final=57.81(72.44 cpu) bang-final=65.04(69.18 cpu) base=57.20(57.21 cpu)
```

### Intermediate procedure alternative, unfinished For

```text
Round 1
artifacts/issue-8212/bench/base:
Ll Parsed, 2 diagnostic(s), 609.9 ms
artifacts/issue-8212/bench/def-type-final:
Ll Parsed, 2 diagnostic(s), 650.6 ms
Round 2
artifacts/issue-8212/bench/def-type-final:
Ll Parsed, 2 diagnostic(s), 602.3 ms
artifacts/issue-8212/bench/base:
Ll Parsed, 2 diagnostic(s), 857.5 ms
Round 3
artifacts/issue-8212/bench/base:
Ll Parsed, 2 diagnostic(s), 839.7 ms
artifacts/issue-8212/bench/def-type-final:
Ll Parsed, 2 diagnostic(s), 782.3 ms
Round 4
artifacts/issue-8212/bench/def-type-final:
Ll Parsed, 2 diagnostic(s), 880.8 ms
artifacts/issue-8212/bench/base:
Ll Parsed, 2 diagnostic(s), 878.7 ms
```

### Intermediate procedure alternative, interleaved saved form

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=7.14(6.50 cpu) def-type-final=6.68(5.81 cpu)
runtime-real 2 def-type-final=6.57(4.87 cpu) base=6.72(5.18 cpu)
runtime-real 3 base=7.24(5.65 cpu) def-type-final=7.02(5.43 cpu)
runtime-real 4 def-type-final=7.41(5.92 cpu) base=7.40(5.71 cpu)
runtime-real 5 base=7.63(6.09 cpu) def-type-final=7.50(5.29 cpu)
runtime-real 6 def-type-final=6.68(5.37 cpu) base=6.52(4.93 cpu)
runtime-real 7 base=9.44(7.61 cpu) def-type-final=9.83(7.84 cpu)
runtime-real 8 def-type-final=8.73(7.32 cpu) base=8.85(7.39 cpu)
runtime-real 9 base=9.27(7.57 cpu) def-type-final=8.97(7.36 cpu)
runtime-real 10 def-type-final=11.06(9.57 cpu) base=11.56(10.88 cpu)
runtime-real 11 base=12.02(9.89 cpu) def-type-final=12.53(11.09 cpu)
runtime-real 12 def-type-final=12.07(10.50 cpu) base=10.83(8.83 cpu)
lsp-real 1 base=8.10(8.29 cpu) def-type-final=7.91(8.07 cpu)
lsp-real 2 def-type-final=6.06(6.11 cpu) base=5.97(6.07 cpu)
lsp-real 3 base=7.35(7.36 cpu) def-type-final=7.43(7.44 cpu)
lsp-real 4 def-type-final=9.91(9.92 cpu) base=10.52(10.50 cpu)
lsp-real 5 base=9.94(9.99 cpu) def-type-final=10.49(10.73 cpu)
lsp-real 6 def-type-final=10.83(11.04 cpu) base=11.34(11.54 cpu)
lsp-real 7 base=8.92(8.96 cpu) def-type-final=9.29(9.30 cpu)
lsp-real 8 def-type-final=6.95(6.96 cpu) base=7.16(7.17 cpu)
lsp-real 9 base=7.56(7.63 cpu) def-type-final=7.34(7.35 cpu)
lsp-real 10 def-type-final=7.03(7.07 cpu) base=7.19(7.12 cpu)
lsp-real 11 base=6.92(6.93 cpu) def-type-final=6.56(6.57 cpu)
lsp-real 12 def-type-final=7.75(7.85 cpu) base=7.81(7.87 cpu)
```

### Intermediate hardware counters, lsp-1-interface-final elapsed

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 interface-final=839.90(933.54 cpu)
lsp-generated 2 interface-final=1006.80(1079.46 cpu)
lsp-generated 3 interface-final=946.94(986.02 cpu)
lsp-generated 4 interface-final=1116.96(1172.11 cpu)
```

### Intermediate hardware counters, lsp-1-interface-final counters

```text
# started on Thu Dec 31 15:06:01 2026

30123182385,,instructions:u,9803018313,100.00,,
21140593617,,cycles:u,9803018313,100.00,,
```

### Intermediate hardware counters, lsp-2-def-type-final elapsed

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 def-type-final=1235.04(1347.07 cpu)
lsp-generated 2 def-type-final=1302.37(1444.78 cpu)
lsp-generated 3 def-type-final=1591.10(1835.61 cpu)
lsp-generated 4 def-type-final=1504.11(1651.41 cpu)
```

### Intermediate hardware counters, lsp-2-def-type-final counters

```text
# started on Thu Dec 31 15:06:10 2026

30633572038,,instructions:u,12830283613,100.00,,
22236605314,,cycles:u,12830283613,100.00,,
```

### Intermediate hardware counters, lsp-3-def-type-final elapsed

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 def-type-final=2811.45(2798.90 cpu)
lsp-generated 2 def-type-final=2456.89(1916.08 cpu)
lsp-generated 3 def-type-final=2097.13(1759.56 cpu)
lsp-generated 4 def-type-final=2217.61(2116.59 cpu)
```

### Intermediate hardware counters, lsp-3-def-type-final counters

```text
# started on Thu Dec 31 15:06:21 2026

30361886161,,instructions:u,16869942026,100.00,,
27065453481,,cycles:u,16869942026,100.00,,
```

### Intermediate hardware counters, lsp-4-interface-final elapsed

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 interface-final=1146.62(1263.50 cpu)
lsp-generated 2 interface-final=1220.03(1274.30 cpu)
lsp-generated 3 interface-final=932.07(986.99 cpu)
lsp-generated 4 interface-final=865.52(941.17 cpu)
```

### Intermediate hardware counters, lsp-4-interface-final counters

```text
# started on Thu Dec 31 15:06:38 2026

29996277356,,instructions:u,11322126223,100.00,,
22441232619,,cycles:u,11322126223,100.00,,
```

### Intermediate hardware counters, runtime-1-base elapsed

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 base=886.24(959.42 cpu)
runtime-generated 2 base=827.60(866.21 cpu)
runtime-generated 3 base=857.10(888.99 cpu)
runtime-generated 4 base=1030.64(1091.73 cpu)
```

### Intermediate hardware counters, runtime-1-base counters

```text
# started on Thu Dec 31 15:05:18 2026

33683990975,,instructions:u,9276282028,100.00,,
24207356939,,cycles:u,9276282028,100.00,,
```

### Intermediate hardware counters, runtime-2-def-type-final elapsed

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 def-type-final=1033.96(1125.86 cpu)
runtime-generated 2 def-type-final=955.22(1017.82 cpu)
runtime-generated 3 def-type-final=825.33(872.81 cpu)
runtime-generated 4 def-type-final=1256.95(1356.20 cpu)
```

### Intermediate hardware counters, runtime-2-def-type-final counters

```text
# started on Thu Dec 31 15:05:27 2026

34180011988,,instructions:u,10033210129,100.00,,
24821828016,,cycles:u,10033210129,100.00,,
```

### Intermediate hardware counters, runtime-3-def-type-final elapsed

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 def-type-final=1051.69(1115.06 cpu)
runtime-generated 2 def-type-final=1039.24(1082.52 cpu)
runtime-generated 3 def-type-final=1154.74(1184.73 cpu)
runtime-generated 4 def-type-final=1389.89(1482.59 cpu)
```

### Intermediate hardware counters, runtime-3-def-type-final counters

```text
# started on Thu Dec 31 15:05:36 2026

35223079459,,instructions:u,10979589137,100.00,,
25955676680,,cycles:u,10979589137,100.00,,
```

### Intermediate hardware counters, runtime-4-base elapsed

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 base=1758.94(1840.75 cpu)
runtime-generated 2 base=1995.35(1906.87 cpu)
runtime-generated 3 base=1648.29(1817.04 cpu)
runtime-generated 4 base=1462.58(1568.51 cpu)
```

### Intermediate hardware counters, runtime-4-base counters

```text
# started on Thu Dec 31 15:05:46 2026

33022848673,,instructions:u,15410536146,100.00,,
26064890188,,cycles:u,15410536146,100.00,,
```

### Finished grammar, four builds

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-real 1 base=9.49(8.35 cpu) bang-final=8.49(8.07 cpu) interface-final=8.76(7.70 cpu) def-type-late=8.04(6.55 cpu)
runtime-real 2 def-type-late=7.37(6.16 cpu) interface-final=8.23(6.62 cpu) bang-final=8.66(8.19 cpu) base=8.36(7.19 cpu)
runtime-real 3 base=8.10(6.80 cpu) bang-final=9.15(7.13 cpu) interface-final=9.29(7.59 cpu) def-type-late=7.71(6.40 cpu)
runtime-real 4 def-type-late=10.42(9.30 cpu) interface-final=9.39(7.54 cpu) bang-final=10.00(8.17 cpu) base=9.82(8.14 cpu)
runtime-real 5 base=9.36(7.29 cpu) bang-final=8.98(7.56 cpu) interface-final=8.89(7.48 cpu) def-type-late=8.59(6.21 cpu)
runtime-real 6 def-type-late=7.52(6.35 cpu) interface-final=7.92(7.13 cpu) bang-final=8.38(6.97 cpu) base=8.37(7.15 cpu)
runtime-real 7 base=8.74(7.31 cpu) bang-final=8.79(7.17 cpu) interface-final=8.34(7.06 cpu) def-type-late=8.64(6.95 cpu)
runtime-real 8 def-type-late=9.86(8.21 cpu) interface-final=10.06(8.26 cpu) bang-final=10.57(8.57 cpu) base=12.04(10.63 cpu)
runtime-real 9 base=10.42(9.71 cpu) bang-final=10.55(9.03 cpu) interface-final=10.12(8.54 cpu) def-type-late=9.48(7.69 cpu)
runtime-real 10 def-type-late=10.92(9.39 cpu) interface-final=10.48(9.47 cpu) bang-final=10.60(8.28 cpu) base=8.95(7.36 cpu)
runtime-real 11 base=8.93(7.41 cpu) bang-final=9.53(7.56 cpu) interface-final=9.35(7.04 cpu) def-type-late=7.42(5.35 cpu)
runtime-real 12 def-type-late=10.13(7.73 cpu) interface-final=8.91(7.22 cpu) bang-final=8.32(6.53 cpu) base=8.15(5.94 cpu)
lsp-real 1 base=13.06(13.15 cpu) bang-final=13.03(13.21 cpu) interface-final=12.55(12.75 cpu) def-type-late=11.44(11.58 cpu)
lsp-real 2 def-type-late=13.37(13.55 cpu) interface-final=14.00(14.26 cpu) bang-final=13.00(13.07 cpu) base=13.43(13.45 cpu)
lsp-real 3 base=17.42(15.98 cpu) bang-final=16.61(15.83 cpu) interface-final=14.40(13.59 cpu) def-type-late=15.55(13.14 cpu)
lsp-real 4 def-type-late=14.44(13.74 cpu) interface-final=17.78(14.77 cpu) bang-final=17.63(14.89 cpu) base=19.86(15.69 cpu)
lsp-real 5 base=9.66(9.67 cpu) bang-final=10.51(10.45 cpu) interface-final=11.60(11.51 cpu) def-type-late=10.57(10.64 cpu)
lsp-real 6 def-type-late=7.40(7.42 cpu) interface-final=8.18(8.19 cpu) bang-final=8.55(8.46 cpu) base=8.17(8.18 cpu)
lsp-real 7 base=7.93(7.94 cpu) bang-final=8.50(8.51 cpu) interface-final=8.24(8.25 cpu) def-type-late=8.41(8.42 cpu)
lsp-real 8 def-type-late=8.50(8.73 cpu) interface-final=7.28(7.29 cpu) bang-final=8.18(8.19 cpu) base=8.54(8.55 cpu)
lsp-real 9 base=9.21(9.22 cpu) bang-final=9.84(9.85 cpu) interface-final=10.69(10.70 cpu) def-type-late=9.81(9.82 cpu)
lsp-real 10 def-type-late=8.26(8.27 cpu) interface-final=7.63(7.68 cpu) bang-final=9.13(9.09 cpu) base=8.32(8.33 cpu)
lsp-real 11 base=8.85(8.86 cpu) bang-final=8.92(8.94 cpu) interface-final=8.11(8.12 cpu) def-type-late=7.57(7.58 cpu)
lsp-real 12 def-type-late=7.71(7.72 cpu) interface-final=7.46(7.47 cpu) bang-final=8.27(8.28 cpu) base=7.41(7.42 cpu)
runtime-generated 1 base=886.11(885.03 cpu) bang-final=1312.50(1445.82 cpu) interface-final=1044.66(1150.56 cpu) def-type-late=863.56(861.76 cpu)
runtime-generated 2 def-type-late=649.95(649.05 cpu) interface-final=767.15(848.64 cpu) bang-final=874.71(984.82 cpu) base=706.22(705.13 cpu)
runtime-generated 3 base=609.23(607.32 cpu) bang-final=901.32(957.93 cpu) interface-final=947.86(1020.37 cpu) def-type-late=781.78(780.92 cpu)
runtime-generated 4 def-type-late=623.70(621.10 cpu) interface-final=969.11(1044.81 cpu) bang-final=1282.32(1403.86 cpu) base=1110.64(1110.03 cpu)
runtime-generated 5 base=596.08(594.13 cpu) bang-final=812.25(891.86 cpu) interface-final=771.26(769.86 cpu) def-type-late=917.82(1006.98 cpu)
runtime-generated 6 def-type-late=653.33(650.18 cpu) interface-final=913.71(1006.96 cpu) bang-final=759.61(759.14 cpu) base=955.96(1077.15 cpu)
runtime-generated 7 base=820.99(823.25 cpu) bang-final=892.47(994.99 cpu) interface-final=810.85(810.50 cpu) def-type-late=1193.83(1328.35 cpu)
runtime-generated 8 def-type-late=674.51(674.61 cpu) interface-final=1047.87(1122.41 cpu) bang-final=976.71(974.27 cpu) base=877.15(959.10 cpu)
runtime-generated 9 base=717.45(713.58 cpu) bang-final=1456.34(1581.05 cpu) interface-final=805.04(803.93 cpu) def-type-late=968.97(1065.56 cpu)
runtime-generated 10 def-type-late=646.77(643.69 cpu) interface-final=976.20(1067.92 cpu) bang-final=686.01(683.47 cpu) base=895.55(1016.84 cpu)
runtime-generated 11 base=592.20(590.77 cpu) bang-final=843.30(938.01 cpu) interface-final=698.50(695.25 cpu) def-type-late=841.90(944.89 cpu)
runtime-generated 12 def-type-late=807.72(807.05 cpu) interface-final=1336.92(1497.79 cpu) bang-final=1392.09(1390.43 cpu) base=1830.32(2031.39 cpu)
lsp-generated 1 base=635.89(649.28 cpu) bang-final=863.34(978.85 cpu) interface-final=780.66(780.68 cpu) def-type-late=979.75(1089.43 cpu)
lsp-generated 2 def-type-late=701.37(701.40 cpu) interface-final=912.38(995.41 cpu) bang-final=1027.39(1085.20 cpu) base=1301.24(1481.05 cpu)
lsp-generated 3 base=939.76(939.77 cpu) bang-final=853.32(853.28 cpu) interface-final=1130.05(1287.38 cpu) def-type-late=1253.55(1407.22 cpu)
lsp-generated 4 def-type-late=1092.21(1045.53 cpu) interface-final=1661.40(1765.99 cpu) bang-final=1438.08(1432.63 cpu) base=2455.65(2518.13 cpu)
lsp-generated 5 base=1355.38(1352.12 cpu) bang-final=1539.95(1642.07 cpu) interface-final=753.94(753.99 cpu) def-type-late=1264.32(1373.70 cpu)
lsp-generated 6 def-type-late=800.77(800.53 cpu) interface-final=866.88(940.93 cpu) bang-final=658.97(659.00 cpu) base=927.84(1023.34 cpu)
lsp-generated 7 base=699.72(699.77 cpu) bang-final=918.85(1013.05 cpu) interface-final=867.80(867.81 cpu) def-type-late=1123.99(1262.91 cpu)
lsp-generated 8 def-type-late=1149.93(1149.91 cpu) interface-final=1441.62(1591.90 cpu) bang-final=1137.39(1137.12 cpu) base=1120.29(1239.87 cpu)
lsp-generated 9 base=815.78(815.81 cpu) bang-final=1524.68(1691.23 cpu) interface-final=1326.16(1295.82 cpu) def-type-late=1369.01(1509.03 cpu)
lsp-generated 10 def-type-late=758.50(755.55 cpu) interface-final=982.00(1100.02 cpu) bang-final=806.10(806.08 cpu) base=1313.20(1406.38 cpu)
lsp-generated 11 base=977.92(978.01 cpu) bang-final=1025.79(1131.57 cpu) interface-final=801.40(801.39 cpu) def-type-late=905.14(983.91 cpu)
lsp-generated 12 def-type-late=735.78(735.77 cpu) interface-final=1106.76(1256.76 cpu) bang-final=799.80(799.81 cpu) base=934.41(1023.65 cpu)
runtime-lexer 1 base=38.37(41.80 cpu) bang-final=36.91(43.03 cpu) interface-final=53.65(61.65 cpu) def-type-late=37.48(42.35 cpu)
runtime-lexer 2 def-type-late=64.94(68.74 cpu) interface-final=47.11(50.78 cpu) bang-final=46.55(46.90 cpu) base=51.17(51.20 cpu)
runtime-lexer 3 base=109.04(113.51 cpu) bang-final=72.41(71.22 cpu) interface-final=76.20(74.67 cpu) def-type-late=63.53(60.91 cpu)
runtime-lexer 4 def-type-late=104.49(88.05 cpu) interface-final=93.51(101.94 cpu) bang-final=97.96(90.65 cpu) base=79.54(66.70 cpu)
runtime-lexer 5 base=82.57(101.19 cpu) bang-final=61.18(61.09 cpu) interface-final=66.44(65.45 cpu) def-type-late=46.62(46.15 cpu)
runtime-lexer 6 def-type-late=47.81(53.94 cpu) interface-final=48.18(55.80 cpu) bang-final=48.45(49.13 cpu) base=50.16(50.17 cpu)
runtime-lexer 7 base=48.05(53.86 cpu) bang-final=46.53(53.07 cpu) interface-final=50.83(54.37 cpu) def-type-late=41.00(41.01 cpu)
runtime-lexer 8 def-type-late=45.64(48.52 cpu) interface-final=47.29(51.40 cpu) bang-final=48.12(50.20 cpu) base=35.16(37.61 cpu)
runtime-lexer 9 base=37.78(43.66 cpu) bang-final=32.13(35.92 cpu) interface-final=33.71(33.84 cpu) def-type-late=27.01(27.02 cpu)
runtime-lexer 10 def-type-late=34.14(40.57 cpu) interface-final=31.51(34.76 cpu) bang-final=32.19(32.42 cpu) base=25.59(25.60 cpu)
runtime-lexer 11 base=40.66(48.89 cpu) bang-final=37.34(40.72 cpu) interface-final=37.95(38.15 cpu) def-type-late=29.31(29.31 cpu)
runtime-lexer 12 def-type-late=36.31(42.96 cpu) interface-final=33.11(36.79 cpu) bang-final=32.76(32.87 cpu) base=31.04(31.05 cpu)
lsp-lexer 1 base=65.73(69.95 cpu) bang-final=66.49(75.57 cpu) interface-final=80.46(87.87 cpu) def-type-late=72.36(75.98 cpu)
lsp-lexer 2 def-type-late=88.74(102.95 cpu) interface-final=71.21(76.39 cpu) bang-final=75.53(76.15 cpu) base=62.93(62.97 cpu)
lsp-lexer 3 base=86.27(96.93 cpu) bang-final=74.68(80.41 cpu) interface-final=72.23(72.74 cpu) def-type-late=66.37(66.38 cpu)
lsp-lexer 4 def-type-late=54.27(60.97 cpu) interface-final=55.92(64.54 cpu) bang-final=57.30(61.89 cpu) base=54.38(54.39 cpu)
lsp-lexer 5 base=54.97(64.59 cpu) bang-final=46.04(49.46 cpu) interface-final=55.32(55.81 cpu) def-type-late=42.18(42.23 cpu)
lsp-lexer 6 def-type-late=94.84(102.02 cpu) interface-final=87.16(101.51 cpu) bang-final=119.83(122.30 cpu) base=109.42(105.73 cpu)
lsp-lexer 7 base=99.18(107.77 cpu) bang-final=86.08(94.09 cpu) interface-final=94.12(95.54 cpu) def-type-late=88.85(88.68 cpu)
lsp-lexer 8 def-type-late=120.11(124.89 cpu) interface-final=86.07(88.91 cpu) bang-final=91.96(88.73 cpu) base=66.99(62.00 cpu)
lsp-lexer 9 base=145.74(105.27 cpu) bang-final=149.87(115.18 cpu) interface-final=145.41(110.93 cpu) def-type-late=118.51(96.46 cpu)
lsp-lexer 10 def-type-late=99.20(108.31 cpu) interface-final=116.01(111.47 cpu) bang-final=120.75(105.36 cpu) base=110.22(82.99 cpu)
lsp-lexer 11 base=133.58(115.39 cpu) bang-final=131.65(116.97 cpu) interface-final=140.08(102.48 cpu) def-type-late=137.30(95.49 cpu)
lsp-lexer 12 def-type-late=114.86(124.13 cpu) interface-final=95.54(97.21 cpu) bang-final=92.36(89.92 cpu) base=85.42(84.71 cpu)
```

### Finished grammar, unfinished For

```text
Round 1
artifacts/issue-8212/bench/base:
Ll Parsed, 2 diagnostic(s), 549.8 ms
artifacts/issue-8212/bench/def-type-late:
Ll Parsed, 2 diagnostic(s), 756.7 ms
Round 2
artifacts/issue-8212/bench/def-type-late:
Ll Parsed, 2 diagnostic(s), 864.6 ms
artifacts/issue-8212/bench/base:
Ll Parsed, 2 diagnostic(s), 578.8 ms
Round 3
artifacts/issue-8212/bench/base:
Ll Parsed, 2 diagnostic(s), 424.7 ms
artifacts/issue-8212/bench/def-type-late:
Ll Parsed, 2 diagnostic(s), 385.5 ms
Round 4
artifacts/issue-8212/bench/def-type-late:
Ll Parsed, 2 diagnostic(s), 444.9 ms
artifacts/issue-8212/bench/base:
Ll Parsed, 2 diagnostic(s), 443.4 ms
```

### Identical baseline LSP control, generated module

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 base-control=965.00(992.21 cpu) base=1008.94(1080.80 cpu)
lsp-generated 2 base=876.35(958.61 cpu) base-control=1079.29(1140.74 cpu)
lsp-generated 3 base-control=896.61(965.46 cpu) base=1000.91(1079.82 cpu)
lsp-generated 4 base=940.80(980.39 cpu) base-control=1082.34(1185.86 cpu)
lsp-generated 5 base-control=934.40(995.33 cpu) base=1058.12(1118.19 cpu)
lsp-generated 6 base=983.51(1076.95 cpu) base-control=1079.29(1110.49 cpu)
lsp-generated 7 base-control=860.54(936.54 cpu) base=1410.20(1482.71 cpu)
lsp-generated 8 base=1218.92(1365.43 cpu) base-control=1665.32(1746.69 cpu)
lsp-generated 9 base-control=1340.88(1506.08 cpu) base=1503.85(1603.32 cpu)
lsp-generated 10 base=2093.88(2318.43 cpu) base-control=2437.28(2517.49 cpu)
lsp-generated 11 base-control=1754.31(1907.33 cpu) base=1541.22(1517.70 cpu)
lsp-generated 12 base=1208.96(1280.62 cpu) base-control=1723.58(1509.84 cpu)
lsp-generated 13 base-control=1510.20(1446.88 cpu) base=2099.27(1818.79 cpu)
lsp-generated 14 base=1431.50(1491.64 cpu) base-control=1407.63(1427.80 cpu)
```

### LSP #8300 stage repeat, generated module

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
lsp-generated 1 bang-final=910.51(989.67 cpu) interface-final=850.91(884.46 cpu)
lsp-generated 2 interface-final=818.79(923.39 cpu) bang-final=833.94(859.50 cpu)
lsp-generated 3 bang-final=832.10(904.52 cpu) interface-final=1024.16(1091.66 cpu)
lsp-generated 4 interface-final=727.48(760.34 cpu) bang-final=886.25(965.68 cpu)
lsp-generated 5 bang-final=998.48(1071.09 cpu) interface-final=1169.34(1225.95 cpu)
lsp-generated 6 interface-final=1226.77(1333.93 cpu) bang-final=1945.38(2079.24 cpu)
lsp-generated 7 bang-final=1622.58(1663.73 cpu) interface-final=1309.28(1430.98 cpu)
lsp-generated 8 interface-final=1789.86(1898.49 cpu) bang-final=1777.73(1927.00 cpu)
lsp-generated 9 bang-final=1415.56(1471.05 cpu) interface-final=1320.74(1397.48 cpu)
lsp-generated 10 interface-final=1269.00(1420.76 cpu) bang-final=2099.51(1750.66 cpu)
lsp-generated 11 bang-final=2599.32(2085.70 cpu) interface-final=3487.99(2615.01 cpu)
lsp-generated 12 interface-final=3901.83(2893.85 cpu) bang-final=3003.45(2755.77 cpu)
lsp-generated 13 bang-final=3660.64(2677.41 cpu) interface-final=3875.04(3234.95 cpu)
lsp-generated 14 interface-final=5541.61(3656.17 cpu) bang-final=4577.02(3100.49 cpu)
```

### Finished grammar paired comparison, generated module

```text
real=10700 chars, generated=569190 chars/20000 lines, lexer=999900 chars
runtime-generated 1 base=2323.12(2349.26 cpu) def-type-late=2434.47(2665.63 cpu)
runtime-generated 2 def-type-late=2292.41(2412.83 cpu) base=2256.00(2289.74 cpu)
runtime-generated 3 base=2810.98(2969.23 cpu) def-type-late=2630.53(2773.45 cpu)
runtime-generated 4 def-type-late=2478.88(2771.47 cpu) base=2296.33(2408.10 cpu)
runtime-generated 5 base=2226.36(2404.81 cpu) def-type-late=2254.98(2264.93 cpu)
runtime-generated 6 def-type-late=2053.58(2197.30 cpu) base=2475.05(2530.98 cpu)
runtime-generated 7 base=2801.03(2867.26 cpu) def-type-late=2973.96(2708.28 cpu)
runtime-generated 8 def-type-late=3210.37(2880.18 cpu) base=3110.37(2832.59 cpu)
runtime-generated 9 base=3370.92(2837.70 cpu) def-type-late=3182.03(2738.99 cpu)
runtime-generated 10 def-type-late=3183.97(2644.91 cpu) base=3430.01(2431.51 cpu)
runtime-generated 11 base=2801.50(2574.56 cpu) def-type-late=2119.95(2228.80 cpu)
runtime-generated 12 def-type-late=2129.54(2209.51 cpu) base=2446.81(2378.60 cpu)
runtime-generated 13 base=2180.38(2305.99 cpu) def-type-late=2123.78(2281.39 cpu)
runtime-generated 14 def-type-late=2110.80(2069.78 cpu) base=2329.57(2345.36 cpu)
lsp-generated 1 base=1594.81(1569.41 cpu) def-type-late=1152.60(1192.50 cpu)
lsp-generated 2 def-type-late=1388.55(1451.45 cpu) base=1461.28(1620.75 cpu)
lsp-generated 3 base=1565.67(1644.69 cpu) def-type-late=1525.63(1735.38 cpu)
lsp-generated 4 def-type-late=1964.31(2069.30 cpu) base=1612.02(1819.14 cpu)
lsp-generated 5 base=1496.29(1586.19 cpu) def-type-late=1502.10(1689.01 cpu)
lsp-generated 6 def-type-late=1726.28(1887.39 cpu) base=1514.27(1738.14 cpu)
lsp-generated 7 base=1462.11(1540.47 cpu) def-type-late=1525.50(1708.81 cpu)
lsp-generated 8 def-type-late=1521.84(1607.84 cpu) base=1544.16(1724.11 cpu)
lsp-generated 9 base=1464.05(1542.95 cpu) def-type-late=1490.15(1655.16 cpu)
lsp-generated 10 def-type-late=1383.80(1451.44 cpu) base=1349.49(1520.21 cpu)
lsp-generated 11 base=1472.26(1563.61 cpu) def-type-late=1629.10(1847.99 cpu)
lsp-generated 12 def-type-late=1534.82(1622.03 cpu) base=1574.77(1733.57 cpu)
lsp-generated 13 base=1554.66(1623.19 cpu) def-type-late=1888.69(2064.56 cpu)
lsp-generated 14 def-type-late=1440.65(1546.55 cpu) base=1800.68(1942.48 cpu)
```
