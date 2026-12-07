# RDCore v0.2.9 against vb6.exe: the parity programs

These are the programs behind HexIDE's card "v0.2.9 against vb6.exe" on your desk: every program where vb6.exe, or a vb6.exe measurement that HexIDE's tests cite, sides against RDCore v0.2.9. There are 862, one folder each, grouped by the HexIDE test class they come from. 2 more are the `Boolean` `For` counter programs, which ran until our 120-second limit rather than printing a different answer, so the card's count doesn't include them.

- **vb6.exe decided 278 of them directly,** 234 on 30 November and 44 on 18 November, with `vb6.exe /make` as native code and as p-code. It built and ran 209, and refused to build 69, as HexIDE does. Their folders hold `vb6.exe.txt`. 7 more come from a test method whose other program vb6.exe refused to build, and say so.
- **The other 577 were not run on vb6.exe.** Their HexIDE tests give the expected lines as a vb6.exe measurement, and each folder's `README.md` quotes the citation. Treat those as HexIDE's record of vb6.exe, not as a fresh run.

## How they ran

- **RDCore v0.2.9** (release archive, e299d04d), Windows x64, through your debug adapter: `launch` with module `Module1` and entry point `HexDumpMain`, once with each engine.
- **HexIDE v0.8.0** (fe1cbe1a9): its runtime tests, whose programs these are. `hexide-v0.8.0.txt` is what its interpreter printed.
- **vb6.exe:** VB6 SP6 (6.00.9782, MSVBVM60 6.00.9848), en-GB user locale. A `Sub Main` calls `HexDumpMain` under `On Error GoTo`, and `Debug.Print` goes to a file through `Print #`, which formats the same. A line `error N description` is that handler reporting an error that reached it. Where the program has its own `Sub Main`, the build renamed it, and the folder says so.
- **Every RDCore line here is v0.2.9's.** We haven't run them on 0.2.12.

## What each folder holds

- The code as RDCore ran it: `Module1.bas` with `Public Sub HexDumpMain()` around the test's code, and any classes and other modules, written as standard VB6 module files (`Attribute VB_Name`, and the usual header for a class).
- `README.md`: the HexIDE test, what differs, and where vb6.exe's answer comes from.
- `vb6.exe.txt` (or `vb6.exe-native.txt` and `vb6.exe-pcode.txt` where the two differ), only where vb6.exe ran it.
- `hexide-v0.8.0.txt`, `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt`.

## Licence

These programs come from HexIDE's runtime tests, which are MIT-licensed. If you take them as RDCore tests, please keep the notice in `LICENSE` with them.

twinBASIC and RDCore are independent projects, each belonging to its own authors. HexIDE names them only to describe how it works with them, and is **not affiliated with, endorsed by, or sponsored by** either.

## By the card's groups

Each count is the programs listed. A few differ from the card's, where the card counted a subject rather than programs, or across test classes. Every program has a folder, and those this index doesn't place under a group are listed at the end.

### Not run

- **`Screen`**, 42: [`ScreenObjectTests`](ScreenObjectTests/)
- **`PropertyBag`**, 100: [`PropertyBagTests`](PropertyBagTests/)
- **An index on a UDT's `Variant` field**, 3: [`VariantFieldIndexTests`](VariantFieldIndexTests/); [`UdtIndexedSetTests`](UdtIndexedSetTests/)
- **`VBA.VbCompareMethod.vbDatabaseCompare`**, 2: [`EnumInBoxConstantTests`](EnumInBoxConstantTests/) (rows 8375, 8381)
- **An empty Collection, `e(Null)` and `e(Empty)`**, 1: [`CollectionTests`](CollectionTests/) (row 7228)

### Refused before running, where vb6.exe builds and runs the program

- **Conditional compilation (`#If Empty Then`)**, 19: [`ConditionalCompilationTests`](ConditionalCompilationTests/) (rows 1055, 1064, 1492, 1558, 1593, 1602, 1811, 1841, 1871, 1982, 2005, 2025, 2130, 2376, 2478, 2485, 2654, 2748, 2855)
- **Built-in functions in an array bound**, 17: [`ModuleLevelArrayBoundTests`](ModuleLevelArrayBoundTests/) (rows 2933, 2962, 2968, 3374, 3387, 3398, 3407, 3419, 3431, 3445, 3460, 3471, 3480, 3496, 3512, 3650, 3656)
- **A default-member call on a class without one**, 11: [`ParameterizedDefaultMemberTests`](ParameterizedDefaultMemberTests/) (rows 8713, 8723, 8762, 8946, 8972, 9108, 9141, 9158, 9175, 9246, 9733)
- **`As New` arrays inside a UDT**, 7: [`UdtFieldArgumentTests`](UdtFieldArgumentTests/) (rows 1769, 1902, 2170, 2267, 2328, 2377, 2450)
- **`LongPtr` read as `Long`**, 6: [`PointerIdentityTests`](PointerIdentityTests/) (rows 3164, 3187, 3343, 3363, 3381, 3404)
- **Assigning to a `ParamArray`**, 4: [`ParamArrayTests`](ParamArrayTests/) (rows 8142, 8562, 8741, 8984)
- **A fixed-length string array passed to `x() As String * 3`**, 3: [`FixedLengthArrayTests`](FixedLengthArrayTests/) (rows 2279, 2327, 2365)
- **An array declared with a type character**, 5: [`DeclarationTypeCharacterTests`](DeclarationTypeCharacterTests/) (rows 1141, 1557); [`TypeCharacterReadTests`](TypeCharacterReadTests/) (rows 5749, 6042); [`RedimDeclarationTests`](RedimDeclarationTests/) (row 4393)
- **`As OLE_COLOR`**, 2: [`UnsetFunctionReturnTests`](UnsetFunctionReturnTests/)
- **`Val(String:="12")` and other named arguments**, 1: [`NamedArgumentTests`](NamedArgumentTests/) (row 1564)
- **`Dim p As Project1.Point`**, 1: [`ModuleScopeTests`](ModuleScopeTests/) (row 2833)
- **`ReDim c(1) As New Class1`**, 1: [`AsNewTests`](AsNewTests/) (row 3779)

### A different answer

- **`StdFont`'s name after a change**, 120: [`FontObjectTests`](FontObjectTests/)
- **`Len` of a UDT holding an object**, 56: [`UdtLenTests`](UdtLenTests/)
- **Parameterized and object-returning default members**, 45: [`ParameterizedDefaultMemberTests`](ParameterizedDefaultMemberTests/) (rows 8736, 8752, 8771, 8783, 8796, 8806, 8814, 8838, 8855, 8863, 8886, 8898, 8920, 8934, 8957, 9064, 9089, 9184, 9202, 9211, 9227, 9266, 9278, 9290, 9574, 9582, 9592, 9604, 9614, 9619, 9716, 9720, 9723, 9729, 9739, 9742, 9750, 9752, 9775, 9779, 9785, 9790, 9840, 9871, 9875)
- **`Err.Raise` with an HRESULT or an out-of-range number**, 28: [`ErrorFidelityTests`](ErrorFidelityTests/)
- **Text compare under a locale**, 33: [`LocaleCompareTests`](LocaleCompareTests/)
- **Conditional-compilation values**, 24: [`ConditionalCompilationTests`](ConditionalCompilationTests/) (rows 1162, 1171, 1182, 1194, 1236, 1341, 1354, 1366, 1390, 1452, 1521, 1531, 1574, 1585, 1684, 1725, 2085, 2109, 2169, 2201, 2356, 2401, 2444, 2472)
- **A default member read as a value**, 16: [`DefaultMemberExecutionTests`](DefaultMemberExecutionTests/)
- **`Join` and `Filter` edge cases**, 10: [`ArrayFunctionsTests`](ArrayFunctionsTests/)
- **`On n GoTo` out of range, and `GoSub` with `Resume Next`**, 9: [`GoSubTests`](GoSubTests/)
- **`CallByName` on a Collection**, 9: [`CallByNameTests`](CallByNameTests/)
- **Lets into a class's default member (`GetO = 27`)**, 8: [`LetIntoObjectTests`](LetIntoObjectTests/)
- **Arithmetic result types**, 8: [`ArithmeticTypeTableTests`](ArithmeticTypeTableTests/)
- **A failed Let leaves the target alone**, 8: [`LetTemporaryFailureTests`](LetTemporaryFailureTests/)
- **`Select Case` matching**, 8: [`SelectCaseMatchingTests`](SelectCaseMatchingTests/); [`CVErrTests`](CVErrTests/); [`CharacterCodeTests`](CharacterCodeTests/); [`OptionCompareTextTests`](OptionCompareTextTests/)
- **Subscript and bound coercion**, 7: [`SubscriptCoercionTests`](SubscriptCoercionTests/)
- **Collection keys that text compare treats as equal (one program adds every pair)**, 1: [`CollectionTests`](CollectionTests/) (row 6887)
- **`TypeName(StrPtr(5))`**, 3: [`PointerIdentityTests`](PointerIdentityTests/) (rows 3110, 3118, 3313)
- **`AscB` and `InStrB`**, 3: [`ByteStringTests`](ByteStringTests/)
- **`StrComp("", "", -1)`**, 3: [`CompareArgumentTests`](CompareArgumentTests/)
- **`Len(Array(1))`**, 1: [`VbDisplayTests`](VbDisplayTests/)
- **`CByte(1) > True`**, 1: [`OperatorPrecedenceTests`](OperatorPrecedenceTests/)
- **`Format(50, "0 units")`**, 1: [`FormatNumericTests`](FormatNumericTests/)
- **`If Null Then ... Else`**, 2: [`ConditionTests`](ConditionTests/)
- **`CDec(0) / 0`**, 3: [`OverflowEdgeTests`](OverflowEdgeTests/)
- **`End Sub` releases a scalar local's object before an array's**, 3: [`ArrayLetCopiesTests`](ArrayLetCopiesTests/)

### Runs, where vb6.exe refuses to compile

- **Module-level constants and bounds**, 23: [`ModuleLevelArrayBoundTests`](ModuleLevelArrayBoundTests/) (rows 2331, 2334, 2345, 2422, 2535, 2542, 2564, 2570, 2976, 2983, 2995, 3000, 3017, 3030, 3081, 3296, 3520, 3529, 3533, 3540, 3546, 3553, 3561)
- **A later `Const` read early**, 11: [`TypeFieldBoundTests`](TypeFieldBoundTests/); [`ProcedureConstOrderTests`](ProcedureConstOrderTests/)
- **In-box constants misused**, 23: [`EnumInBoxConstantTests`](EnumInBoxConstantTests/) (rows 8265, 8267, 8270, 8272, 8273, 8275, 8276, 8278, 8280, 8281, 8284, 8287, 8303, 8304, 8312, 8320, 8323, 8326, 8386, 8391, 8439, 8606, 8610)
- **`LSet` between UDTs where one has a `String` field**, 8: [`LsetUdtTests`](LsetUdtTests/) (rows 976, 981, 993, 1009, 1021, 1031, 1040, 1049)
- **Fixed-length string arrays given to `ReDim ... As` another type or to a `Variant` parameter**, 8: [`FixedLengthArrayTests`](FixedLengthArrayTests/) (rows 2151, 2158, 2807, 2817, 2831, 2836, 2846, 3751)
- **Names declared twice**, 7: [`DeclaredTwiceTests`](DeclaredTwiceTests/)
- **A duplicate `DefInt`**, 7: [`DefTypeTests`](DefTypeTests/) (rows 8730, 8735, 8738, 8740, 8742, 8745, 8748)
- **`VBA.Len` of a module's or a private class's UDT**, 6: [`VbaQualifiedLenTests`](VbaQualifiedLenTests/) (rows 161, 208, 222, 268, 288, 327)
- **`Dim [_x] As Long`**, 5: [`BracketedMemberTests`](BracketedMemberTests/)
- **Type characters vb6.exe rejects (`Dim x% As Integer` and others)**, 10: [`AssignmentTypeCharacterTests`](AssignmentTypeCharacterTests/); [`DeclarationTypeCharacterTests`](DeclarationTypeCharacterTests/) (rows 1565, 1573, 1577); [`TypeCharacterReadTests`](TypeCharacterReadTests/) (rows 6274, 6322, 6985); [`FunctionTypeCharacterTests`](FunctionTypeCharacterTests/)
- **Named arguments vb6.exe rejects (`Abs(Number:=-3)` and others)**, 4: [`NamedArgumentTests`](NamedArgumentTests/) (rows 1667, 1739, 1779, 2310)
- **`#If Len(5) = 2`**, 4: [`ConditionalCompilationTests`](ConditionalCompilationTests/) (rows 558, 827, 835, 915)
- **`LSet` on a class member**, 3: [`LsetRsetTests`](LsetRsetTests/)
- **A `For` counter declared `Boolean` or `String`**, 4: [`ResumeNextIntoABlockTests`](ResumeNextIntoABlockTests/) (rows 9405, 9486, 9452, 9513)

### Not named on the card

These programs are part of the same run, but the card didn't name their group.

- [`AppLoggingTests`](AppLoggingTests/), 1
- [`AsNewTests`](AsNewTests/), 4
- [`ByRefElementTests`](ByRefElementTests/), 1
- [`ByRefUndeclaredTests`](ByRefUndeclaredTests/), 1
- [`CVarTests`](CVarTests/), 1
- [`CaseMappingTests`](CaseMappingTests/), 1
- [`CashFlowIntrinsicTests`](CashFlowIntrinsicTests/), 2
- [`ChainedIndexTests`](ChainedIndexTests/), 3
- [`ClassInitializeSiblingCallTests`](ClassInitializeSiblingCallTests/), 1
- [`CollectionEnumeratorTests`](CollectionEnumeratorTests/), 7
- [`CollectionTests`](CollectionTests/), 9
- [`ConstTypeCharacterTests`](ConstTypeCharacterTests/), 1
- [`DebugAssertTests`](DebugAssertTests/), 1
- [`DebugPrintListTests`](DebugPrintListTests/), 1
- [`DefTypeTests`](DefTypeTests/), 1
- [`DepreciationTests`](DepreciationTests/), 1
- [`EnumTests`](EnumTests/), 1
- [`ErlTests`](ErlTests/), 1
- [`ErrLifetimeTests`](ErrLifetimeTests/), 1
- [`ErrorLocationTests`](ErrorLocationTests/), 1
- [`FixedLengthStorageTests`](FixedLengthStorageTests/), 1
- [`FormatNumericAdvancedTests`](FormatNumericAdvancedTests/), 1
- [`IIfChooseTests`](IIfChooseTests/), 2
- [`InBoxConstantTests`](InBoxConstantTests/), 2
- [`InspectionFunctionsTests`](InspectionFunctionsTests/), 1
- [`LenTests`](LenTests/), 2
- [`LetIntoObject4675Tests`](LetIntoObject4675Tests/), 1
- [`LoadResourceTests`](LoadResourceTests/), 3
- [`LsetUdtTests`](LsetUdtTests/), 2
- [`ModuleLevelArrayBoundTests`](ModuleLevelArrayBoundTests/), 1
- [`ModulePropertyStoreTests`](ModulePropertyStoreTests/), 1
- [`ModuleScopeTests`](ModuleScopeTests/), 1
- [`MsgBoxStyleAndColorTests`](MsgBoxStyleAndColorTests/), 1
- [`NegativeLiteralTests`](NegativeLiteralTests/), 1
- [`NumericComparisonTests`](NumericComparisonTests/), 1
- [`ObjPtrTests`](ObjPtrTests/), 2
- [`ObjectAsValueTests`](ObjectAsValueTests/), 7
- [`ParamArrayTests`](ParamArrayTests/), 1
- [`ParameterizedDefaultMemberTests`](ParameterizedDefaultMemberTests/), 1
- [`PredeclaredClassTests`](PredeclaredClassTests/), 9
- [`PublicNamesAcrossModulesTests`](PublicNamesAcrossModulesTests/), 1
- [`RedimDeclarationTests`](RedimDeclarationTests/), 2
- [`RedimPreserveTests`](RedimPreserveTests/), 2
- [`ResumeNextIntoABlockTests`](ResumeNextIntoABlockTests/), 1
- [`SettingsTests`](SettingsTests/), 1
- [`StaticTests`](StaticTests/), 2
- [`StringIntrinsicTests`](StringIntrinsicTests/), 3
- [`TypedArrayLetTests`](TypedArrayLetTests/), 3
- [`UdtArrayTests`](UdtArrayTests/), 2
- [`UdtFieldArgumentTests`](UdtFieldArgumentTests/), 3
- [`UdtObjectFieldTests`](UdtObjectFieldTests/), 1
- [`UdtTests`](UdtTests/), 1
- [`VbLocaleTests`](VbLocaleTests/), 2
- [`VbaQualifiedLenTests`](VbaQualifiedLenTests/), 1
