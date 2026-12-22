using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Interpreter;

public partial class BasicInterpreter
{
    // SP6 native and p-code measurements: #4520, oracle PR #4759. Dispatch shares the parse-tree helpers.
    private async Task<Vb6Value> CallControlByName(Vb6Value receiver, string name, long kind, IReadOnlyList<CallArg> callArgs,
        Stack<List<Vb6Value>>? callerFrames)
    {
        if (kind == 0) throw CallByNameMissingMember();
        if (kind is not (1 or 2 or 3 or 4 or 8))
            throw new NotImplementedException("CallByName call-type combination is not implemented (#7723)");
        var args = new List<Vb6Value>();
        for (var i = 3; i < callArgs.Count; i++) args.Add(callArgs[i].Value);
        if (receiver.Value is VbObject form)
            return await CallFormByName(form, receiver, name, kind, callArgs, args, callerFrames);

        var control = (Control)receiver.Value!;
        if (control is VBUserControl && kind == 2 && args.Count == 0 && UserControlMembers.LacksExtenderProperty(name)
            && PlacedUserControlMembers.IsUnexposed(receiver, name))
            UserControlMembers.Check(receiver.ViewedAs("Object"), name, reading: true);
        if (control is VBOLE)
        {
            if (kind != 2 || args.Count != 0) throw OleMembers.Refused(name);
            // #790's default-member probe read 394 on the write-only OLE default.
            if (IsCallByNameDefault(name))
                throw new VBRunTimeException(VBStandardError.PropertyGetCantBeExecutedOnWriteOnlyProperty);
            try
            {
                return await ControlMembers.Read(receiver, name, null);
            }
            catch (VBRunTimeException ex) when (ex.Error.ErrNo == VBStandardError.NoObject.ErrNo
                || ex.Error.ErrNo == VBStandardError.ObjectNotAnArray.ErrNo)
            {
                // Oracle PR #5333: these two errors keep their numbers through CallByName and lose their descriptions.
                throw new VBRunTimeException(new VBStandardError(ex.Error.ErrNo, VbErrorMessages.ApplicationDefined));
            }
        }
        if (control is not VBCommonDialog && !ControlObjectType.IsIntrinsic(VB6BuiltIns.ControlTypeName(control)))
            throw new NotImplementedException("CallByName on this control is not implemented (#7723)");
        receiver = new Vb6Value(control).ViewedAs("Object");
        var usesDefault = IsCallByNameDefault(name);
        if (usesDefault)
        {
            name = control switch
            {
                VBImage or VBPictureBox => "Picture",
                VBMenu or VBMenuSeparator => "Enabled",
                _ => ControlMembers.DefaultMember(receiver, inLet: true)
                    ?? throw new NotImplementedException("CallByName default member on this control is not implemented (#7723)"),
            };
        }

        var property = name.ToUpperInvariant();
        if (control is VBTimer && (property is "ADDITEM" or "REMOVEITEM" or "CLEAR" or "REFRESH"))
            throw CallByNameMissingMember();
        var method = AvaloniaMethodsInteroperability.CallByNameArity(control, name);
        if (method is not null)
        {
            if (kind is not (1 or 3)) throw CallByNameMissingMember();
            CallByNameArity(args.Count, method.Value.Min, method.Value.Max);
            if (name.Equals("Refresh", StringComparison.OrdinalIgnoreCase))
            {
                if (control is not VBCommandButton)
                    throw new NotImplementedException("CallByName Refresh result is unmeasured and not implemented (#991, #7723)");
                control.InvalidateVisual();
                return new Vb6Value(Vb6Value.ValueType.EmptyVariant);
            }
            var result = await receiver.CallAsync(name, args, null);
            return result == Vb6Value.Nothing ? new Vb6Value(Vb6Value.ValueType.EmptyVariant) : result;
        }
        if (kind == 1) throw CallByNameMissingMember();
        var indexed = ListMembers.IsList(control) && (name.Equals("List", StringComparison.OrdinalIgnoreCase)
            || (control is VBListBox && name.Equals("Selected", StringComparison.OrdinalIgnoreCase))
            || (!FileSystemListMembers.IsFileSystemList(control) && name.Equals("ItemData", StringComparison.OrdinalIgnoreCase)));
        if (control is VBTimer && !TimerMembers.HasProperty(name)) throw CallByNameMissingMember();
        try
        {
            if (kind is 2 or 3)
            {
                CheckCallByNamePropertyArity(args.Count, indexed ? 1 : 0, writing: false);
                // The measured Label read is VbGet of Tag (#7539).
                var value = await ControlMembers.Read(receiver, name, indexed ? args : null, classifyMissing: true);
                if (usesDefault && (control is VBImage or VBPictureBox) && value.Value is PanelPicture picture)
                {
                    if (picture.FileBytes.Length == 0) return new Vb6Value(0L);
                    throw new NotImplementedException("CallByName on a nonempty default picture handle is not implemented (#7723)");
                }
                return value;
            }

            if (kind == 4) CheckCallByNamePropertyArity(args.Count, indexed ? 2 : 1, writing: true);
            else CallByNameArity(args.Count, indexed ? 2 : 1, indexed ? 2 : 1);
            var operand = args[^1];
            args.RemoveAt(args.Count - 1);
            if ((kind == 8 || IsCallByNameObject(operand)) && WriteCallByNameObject(control, property, kind, operand))
                return new Vb6Value(Vb6Value.ValueType.EmptyVariant);
            if (kind == 8)
            {
                var current = await ControlMembers.Read(receiver, name, indexed ? args : null, classifyMissing: true);
                if (IsCallByNameObject(current))
                    throw new NotImplementedException("CallByName Set on this object property is not implemented (#7723)");
                throw CallByNameMissingMember();
            }
            if (ListMembers.IsList(control) && property == "LISTCOUNT")
                throw new VBRunTimeException(VBStandardError.PropertySetCantBeUsedWithAReadOnlyProperty);

            var scalar = ObjectAsValue.Scalar(await ResolveDefaultMember(operand, callerFrames: callerFrames), null);
            if (control is VBImage && property == "PICTURE")
                throw new VBRunTimeException(VBStandardError.TypeMismatch);
            if (usesDefault && control is VBFileListBox file && VbNumeric.IsCoreNumeric(scalar.Type))
                file.RequireFileName(ListMembers.Text(scalar));
            if (!ControlMembers.TryWrite(receiver, name, indexed ? args : null, scalar))
            {
                VB6ControlMembers.RefuseUnresolved(receiver, name);
                throw CallByNameMissingMember();
            }
            return new Vb6Value(Vb6Value.ValueType.EmptyVariant);
        }
        catch (VBMethodOrDataMemberNotFoundException)
        {
            throw CallByNameMissingMember();
        }
        catch (VBRunTimeException ex) when ((control is VBCommandButton && (property is "STYLE" or "NAME")
            || control is VBTimer && (property is "LEFT" or "TOP"))
            && ex.Error.ErrNo == VBStandardError.PropertySetCantBeExecutedAtRunTime.ErrNo)
        {
            // #7569 and the Timer oracle (#801) record 382 without the property name through CallByName.
            throw new VBRunTimeException(VBStandardError.PropertySetCantBeExecutedAtRunTime);
        }
        catch (VBRunTimeException ex) when (control is VBTimer && (property is "LEFT" or "TOP"
            && ex.Error.ErrNo == VBStandardError.PropertyGetCantBeExecutedAtRunTime.ErrNo
            || property == "INDEX" && ex.Error.ErrNo == VBStandardError.ObjectNotAnArray.ErrNo))
        {
            // The Timer oracle (#801) records the dispatch descriptions for 393 and 343.
            throw new VBRunTimeException(property == "INDEX"
                ? new VBStandardError(ex.Error.ErrNo, VbErrorMessages.ApplicationDefined)
                : VBStandardError.PropertyGetCantBeExecutedAtRunTime);
        }
    }

    private async Task<Vb6Value> CallFormByName(VbObject form, Vb6Value receiver, string name, long kind,
        IReadOnlyList<CallArg> callArgs, List<Vb6Value> args, Stack<List<Vb6Value>>? callerFrames)
    {
        if (IsCallByNameDefault(name))
        {
            if (kind is not (2 or 3)) throw CallByNameMissingMember();
            CallByNameArity(args.Count, 1, 1);
            return await Loading((Form: form, Args: args), static s => FormMembers.ControlsItem(s.Form, s.Args));
        }
        var members = form.ClassDef.PrePass;
        if (members.Procedures.ContainsKey(name) || members.Properties.ContainsKey(name) || members.PublicVariables.Contains(name))
            return await CallInstanceByName(form, receiver, name, kind, callArgs, callerFrames);
        if (members.PrivateVariables.Contains(name)) throw CallByNameMissingMember();

        var (found, field) = await ReadVariable(form.InstanceEnv, name);
        if (found && field.Value is ControlArrayGroup group && name.Equals(group.Name, StringComparison.OrdinalIgnoreCase))
        {
            if (kind is not (2 or 3)) throw CallByNameMissingMember();
            CallByNameArity(args.Count, 0, 1);
            return args.Count == 0 ? field : ExpressionExecutor.ReadControlArrayElement(group, args[0], null);
        }
        if (found && field.Value is Control namedControl
            && name.Equals(VBProps.GetName(namedControl), StringComparison.OrdinalIgnoreCase))
        {
            if (kind == 4) throw new VBRunTimeException(VBStandardError.TypeMismatch);
            if (kind is not (2 or 3)) throw CallByNameMissingMember();
            CallByNameArity(args.Count, 0, 0);
            return field;
        }
        if (!FormMembers.IsMember(form, name, out var member)) throw CallByNameMissingMember();
        var window = await Loading((Form: form, Member: name), static s => s.Form.BuiltInMembersFor(s.Member));
        if (member.IsMethod)
        {
            if (kind is not (1 or 3)) throw CallByNameMissingMember();
            CallByNameArity(args.Count, member.RequiredArgs, member.MaxArgs);
            if (name.Equals("Refresh", StringComparison.OrdinalIgnoreCase))
                throw new NotImplementedException("CallByName Refresh result is unmeasured and not implemented (#991, #7723)");
            var result = FormMembers.Call(form, name, args);
            return result == Vb6Value.Nothing ? new Vb6Value(Vb6Value.ValueType.EmptyVariant) : result;
        }
        if (kind is 2 or 3)
        {
            CheckCallByNamePropertyArity(args.Count, 0, writing: false);
            return FormMembers.Read(form, name);
        }
        if (kind == 1 || kind == 8 && !member.CanSet) throw CallByNameMissingMember();
        if (kind == 4) CheckCallByNamePropertyArity(args.Count, 1, writing: true);
        else CallByNameArity(args.Count, 1, 1);
        if (window is not null && (kind == 8 || IsCallByNameObject(args[0]))
            && WriteCallByNameObject(window, name.ToUpperInvariant(), kind, args[0]))
            return new Vb6Value(Vb6Value.ValueType.EmptyVariant);
        if (kind == 8)
            throw new NotImplementedException("CallByName Set on this object property is not implemented (#7723)");
        FormMembers.Write(form, name, member,
            ObjectAsValue.Scalar(await ResolveDefaultMember(args[0], callerFrames: callerFrames), null), lateBound: true);
        return new Vb6Value(Vb6Value.ValueType.EmptyVariant);
    }

    private static bool IsCallByNameDefault(string name) =>
        name.Length == 0 || name.Equals("_Default", StringComparison.OrdinalIgnoreCase);

    private static bool WriteCallByNameObject(Control control, string property, long kind, Vb6Value value)
    {
        switch (property)
        {
            case "FONT" when ControlFont.AppliesTo(control):
                if (ControlFont.IsAbsent(control)) throw CallByNameMissingMember();
                if (value.Value is PanelPicture) throw new VBRunTimeException(VBStandardError.TypeMismatch);
                if (value.Value is not ControlFont && value != Vb6Value.Nothing)
                    throw new NotImplementedException("CallByName Font Set conversion is not implemented (#7723)");
                ControlFont.Set(control, value);
                return true;
            case "PICTURE" when control is VBImage or VBPictureBox or VBCommandButton:
                if (value.Value is not PanelPicture && value != Vb6Value.Nothing)
                    throw new NotImplementedException("CallByName Picture Set conversion is not implemented (#7723)");
                return AvaloniaInteroperability.TrySetCallByNamePicture(control, value);
            case "DRAGICON" when control is VBCommandButton or VBPictureBox or VBImage or VBTextBox:
            case "MOUSEICON" when control is VBCommandButton:
                return ControlDragIcon.SetFromCallByName(control, property == "MOUSEICON", value);
            case "PARENT" when kind == 8 && (control is VBTimer || ContainerMembers.TryGet(control, "Parent", out _)):
                throw new VBRunTimeException(VBStandardError.PropertySetCantBeUsedWithAReadOnlyProperty);
            case "CONTAINER" when kind == 8:
                return ContainerMembers.TrySet(control, value);
            default:
                return false;
        }
    }

    private static VBRunTimeException CallByNameMissingMember() =>
        new(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);

    private static void CheckCallByNamePropertyArity(int count, int expected, bool writing)
    {
        if (writing && count == 0)
            throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportNamedArguments);
        if (count != expected && (expected == 0 || count == 0))
            throw new VBRunTimeException(VBStandardError.NeedPropertyArrayIndex);
        CallByNameArity(count, expected, expected);
    }

    private static void CallByNameArity(int count, int min, int max)
    {
        if (count < min || count > max)
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
    }
}
