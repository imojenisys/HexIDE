using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Interpreter;

public partial class BasicInterpreter
{
    // Keep the original CallArgs: RunProcedure's binder shares caller storage for ByRef parameters.
    internal async Task<Vb6Value> CallByName(IReadOnlyList<CallArg> callArgs, Stack<List<Vb6Value>>? callerFrames)
    {
        if (NamedArguments.Any(callArgs))
            await VB6BuiltIns.ArrangeIntrinsicArguments("CallByName", callArgs); // Measured compile error, #4145.
        if (callArgs.Count >= 1 && callArgs[0].Value.Value is Control control)
            VBProps.RefuseIfRemoved(control);
        foreach (var arg in callArgs)
        {
            arg.Value.RefuseOddBytes("CallByName");
            if (arg.Omitted)
                throw new NotImplementedException("CallByName omitted arguments are not implemented (#4520)");
        }
        if (callArgs.Count < 3)
            throw new NotImplementedException("CallByName with fewer than three arguments is not implemented (#4520)");
        var receiver = callArgs[0].Value;
        if (receiver.Value is BuiltinControls.VBUserControl.Extender)
            throw BuiltinControls.VBUserControl.Extender.Refused("CallByName on Extender");
        if (receiver.Type == Vb6Value.ValueType.Object && receiver.Value is null)
            throw new VBRunTimeException(VBStandardError.InvalidProcedureCall);
        if (receiver.Value is not (VbObject or VbCollection or VbErr)
            && receiver.Type != Vb6Value.ValueType.Object && receiver.Type != Vb6Value.ValueType.Control
            && receiver.Type != Vb6Value.ValueType.CSharpProxyObject)
            throw new VBRunTimeException(VBStandardError.ObjectRequired);
        if (callArgs[1].Value.IsNull)
            throw new VBRunTimeException(VBStandardError.InvalidUseOfNull);
        if (callArgs[1].Value.Type != Vb6Value.ValueType.String
            || (callArgs[2].Value.Type != Vb6Value.ValueType.Integer && callArgs[2].Value.Type != Vb6Value.ValueType.Long))
            throw new NotImplementedException("CallByName name/call-type conversion is not implemented (#4520)");
        var name = (string)callArgs[1].Value.Value!;
        var kind = Convert.ToInt64(callArgs[2].Value.Value);
        Vb6Value GetResult(Vb6Value result) => kind == 2 ? result.AsVariant() : result;
        // #6899: VbGet on the form's placed control reaches its public Enabled getter once.
        if (kind == 2 && callArgs.Count == 3 && name.Equals("Enabled", StringComparison.OrdinalIgnoreCase)
            && PlacedUserControlMembers.Instance(receiver) is { } placed
            && PlacedUserControlMembers.HasPublicEnabledAccessor(placed, PlacedUserControlMembers.Access.Read))
            receiver = PlacedUserControlMembers.Resolve(receiver, name, PlacedUserControlMembers.Access.Read);
        if (receiver.Value is VbObject { ClassDef.Kind: InterpreterModuleKind.Class } obj)
            return GetResult(await CallInstanceByName(obj, receiver, name, kind, callArgs, callerFrames));
        if (receiver.Value is Control || receiver.Value is VbObject { ClassDef.Kind: InterpreterModuleKind.Form })
        {
            var result = await CallControlByName(receiver, name, kind, callArgs, callerFrames);
            // CallByName shares the property getters. A String read through VbGet is a Variant (#7539).
            return kind == 3 && result.Type == Vb6Value.ValueType.String && result.HasFixedType
                ? result.AsVariant()
                : GetResult(result);
        }
        if (receiver.Value is VbCollection collection)
        {
            if (kind == 2 && (name.Equals("Count", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Item", StringComparison.OrdinalIgnoreCase)))
                throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
            if (kind == 4 && name.Equals("Item", StringComparison.OrdinalIgnoreCase))
                throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
            if (kind == 1)
            {
                var add = name.Equals("Add", StringComparison.OrdinalIgnoreCase);
                var item = name.Equals("Item", StringComparison.OrdinalIgnoreCase);
                var count = name.Equals("Count", StringComparison.OrdinalIgnoreCase);
                var remove = name.Equals("Remove", StringComparison.OrdinalIgnoreCase);
                if (!add && !item && !count && !remove)
                    throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
                var values = new List<Vb6Value>();
                for (var i = 3; i < callArgs.Count; i++) values.Add(callArgs[i].Value);
                // CallByName's own arity error is 450, not late-bound Count's 451 (#4688).
                if ((count && values.Count != 0) || (item && values.Count == 0))
                    throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
                // Only the measured argument shapes in this slice; don't inherit Collection's direct-call arity errors.
                if ((add && values.Count is >= 1 and <= 3)
                    || ((item || remove) && values.Count == 1) || (count && values.Count == 0))
                    return await collection.CallAsync(name, values) ?? new Vb6Value(Vb6Value.ValueType.EmptyVariant);
            }
        }
        if (receiver.Value is VbErr err && name.Equals("Number", StringComparison.OrdinalIgnoreCase)
            && kind == 2 && callArgs.Count == 3)
            return GetResult(new Vb6Value(err.Number));
        throw new NotImplementedException("CallByName for this member/call type is not implemented (#4520)");
    }

    private async Task<Vb6Value> CallInstanceByName(VbObject obj, Vb6Value receiver, string name, long kind,
        IReadOnlyList<CallArg> callArgs, Stack<List<Vb6Value>>? callerFrames)
    {
        var isForm = obj.ClassDef.Kind == InterpreterModuleKind.Form;
        if (kind is 0 or 16 || name.Length == 0) throw CallByNameMissingMember();
        if (kind is not (1 or 2 or 3 or 4 or 8))
            throw new NotImplementedException("CallByName call-type combination is not implemented (#7723)");
        var memberArgs = new List<CallArg>();
        for (var i = 3; i < callArgs.Count; i++) memberArgs.Add(callArgs[i]);
        ProcedureInfo? procedure;
        if (obj.ClassDef.PrePass.Procedures.TryGetValue(name, out var method))
        {
            if (isForm && (IsFormEventProcedure(obj, method) || !PlacedUserControlMembers.IsPublic(method)))
                throw CallByNameMissingMember();
            if (obj.ClassDef.HostedControl && method.IsPrivate)
                throw new NotImplementedException("CallByName private members are not implemented (#4520)");
            PlacedUserControlMembers.RefuseNonPublicClassMember(obj, method);
            if (kind == 2)
                throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
            if (isForm && kind is not (1 or 3)) throw CallByNameMissingMember();
            if (kind is not (1 or 3))
                throw new NotImplementedException("CallByName method call type is not implemented (#7723)");
            procedure = method;
        }
        else if (obj.ClassDef.PrePass.Properties.TryGetValue(name, out var property))
        {
            procedure = kind switch { 2 => property.Get, 4 => property.Let, 8 => property.Set, _ => null };
            if (isForm && !PlacedUserControlMembers.IsPublic(procedure)) throw CallByNameMissingMember();
            if (procedure is null || (obj.ClassDef.HostedControl && procedure.IsPrivate))
                throw new NotImplementedException("CallByName property accessor is not implemented (#4520)");
            PlacedUserControlMembers.RefuseNonPublicClassMember(obj, procedure);
        }
        else if (obj.ClassDef.PrePass.PublicVariables.Contains(name))
        {
            NoteMemberAccess(obj, name);
            var (_, field) = await ReadVariable(obj.InstanceEnv, name);
            if (isForm)
                return await CallFormFieldByName(obj, name, kind, memberArgs, field, callerFrames);
            if (kind is 2 or 3 && memberArgs.Count == 0 && VbNumeric.IsDeclarableScalar(field.Type))
                return field;
            if (kind == 4 && memberArgs.Count == 1 && VbNumeric.IsDeclarableScalar(field.Type))
            {
                ExecutionContext.TryUpdateVariable(obj.InstanceEnv, name, CopyForStore(memberArgs[0].Value));
                await ReleaseRef(field);
                return new Vb6Value(Vb6Value.ValueType.EmptyVariant);
            }
            throw new NotImplementedException("CallByName field assignment/indexing is not implemented (#4520)");
        }
        else if (!isForm && obj.ClassDef.PrePass.PrivateVariables.Contains(name))
            throw new NotImplementedException("CallByName private members are not implemented (#4520)");
        else
            throw CallByNameMissingMember();

        // For VbLet, the binder supplies the omitted Optional index (#6616).
        // CallByName also leaves trailing optional indexes out of a Property Set (#7723).
        if (procedure.Accessor is "Let" or "Set" && memberArgs.Count > 0 && memberArgs.Count < procedure.Parameters.Count
            && procedure.Parameters.Skip(memberArgs.Count - 1).SkipLast(1).All(p => p.Optional && !p.ParamArray))
        {
            var missing = procedure.Parameters.Count - memberArgs.Count;
            while (missing-- > 0)
                memberArgs.Insert(memberArgs.Count - 1, new CallArg(Vb6Value.Missing, null));
        }

        for (var i = 0; i < procedure.Parameters.Count; i++)
        {
            var parameter = procedure.Parameters[i];
            if (parameter.ParamArray) break;
            if (i >= memberArgs.Count && !parameter.Optional)
                throw new VBRunTimeException(VBStandardError.ArgumentNotOptionalOrInvalidPropertyAssignment);
        }
        if (memberArgs.Count > procedure.Parameters.Count && !procedure.Parameters.Any(p => p.ParamArray))
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
        return await RunProcedure(obj.ClassDef, procedure, memberArgs, obj.InstanceEnv, receiver, callerFrames)
            ?? new Vb6Value(Vb6Value.ValueType.EmptyVariant);
    }

    private async Task<Vb6Value> CallFormFieldByName(VbObject form, string name, long kind,
        IReadOnlyList<CallArg> args, Vb6Value old, Stack<List<Vb6Value>>? callerFrames)
    {
        if (kind == 1) throw CallByNameMissingMember();
        var declaration = ExecutionContext.DeclarationOf(form.InstanceEnv, name);
        if (old.Type.IsArray || declaration is not { } slot)
            throw new NotImplementedException("CallByName on this form field is not implemented (#7723)");
        if (kind is 2 or 3)
        {
            CallByNameArity(args.Count, 0, 0);
            return old;
        }
        CallByNameArity(args.Count, 1, 1);
        if (form.ClassDef.PrePass.WithEventsNames.Contains(name))
            throw new NotImplementedException("CallByName assignment to a WithEvents field is not implemented (#7723)");
        var value = args[0].Value;
        if (kind == 8)
        {
            if (slot.Scalar is not null) throw CallByNameMissingMember();
            if (!IsCallByNameObject(value))
                throw new NotImplementedException("CallByName Set with a non-object value is not implemented (#7723)");
        }
        else
        {
            if (slot.Class is not null && !slot.IsVariant)
            {
                if (slot.Class.Equals("Object", StringComparison.OrdinalIgnoreCase) && IsCallByNameObject(value))
                    throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
                throw new NotImplementedException("CallByName Let on this object field is not implemented (#7723)");
            }
            value = ObjectAsValue.Scalar(await ResolveDefaultMember(value, callerFrames: callerFrames), null);
        }

        var stored = CopyForStore(value);
        ExecutionContext.TryUpdateVariable(form.InstanceEnv, name, stored);
        AddRef(stored);
        await ReleaseRef(old);
        return new Vb6Value(Vb6Value.ValueType.EmptyVariant);
    }

    private static bool IsCallByNameObject(Vb6Value value) =>
        value.Type == Vb6Value.ValueType.Control || value.Type == Vb6Value.ValueType.Object
            || value.Type == Vb6Value.ValueType.CSharpProxyObject;

    private static bool IsFormEventProcedure(VbObject form, ProcedureInfo method)
    {
        if (method.IsFunction || !method.Name.Contains('_')
            || FormRoot.View(form.FormWindow)?.Context.FormDefinition is not { } definition)
            return false;
        foreach (var component in definition.Components)
        {
            var prefix = component.BaseClass is Components.FormComponentClass
                ? (form.ClassDef.IsMdiForm ? "MDIForm" : "Form")
                : component.GetPropertyOrDefault(VBProperties.NameProperty);
            if (component.BaseClass.Events.Any(e => method.Name.Equals($"{prefix}_{e.Name}", StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        return false;
    }
}
