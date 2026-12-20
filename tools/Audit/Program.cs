// Usage: Audit <MotorGuard.dll> <approved-strings.txt> [--write-strings]
// Fails (exit 1) on: P/Invoke, any Mission Planner type or member outside the allowlist, setter/invoke-style
// reflection, event subscriptions other than on our own menu items, forbidden APIs, and any identifier-like
// string literal that is not in the reviewed list.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;

internal static class Program
{
    // Mission Planner surface the plugin may link against directly.
    private static readonly HashSet<string> MpTypes = new HashSet<string> { "MissionPlanner.Plugin.Plugin", "MissionPlanner.Plugin.PluginHost" };
    private static readonly HashSet<string> MpMembers = new HashSet<string>
    {
        "MissionPlanner.Plugin.Plugin::.ctor", "MissionPlanner.Plugin.Plugin::get_Host", "MissionPlanner.Plugin.Plugin::set_loopratehz",
        // The plugin's own overrides, called through the base-class slot (Loaded calls Init; logging reads Version).
        "MissionPlanner.Plugin.Plugin::Init", "MissionPlanner.Plugin.Plugin::get_Version",
    };

    // Member references that would let the plugin write, call or hook into anything.
    private static readonly string[] Forbidden =
    {
        "System.Reflection.PropertyInfo::SetValue", "System.Reflection.FieldInfo::SetValue", "System.Reflection.MethodBase::Invoke",
        "System.Reflection.MethodInfo::Invoke", "System.Reflection.ConstructorInfo::Invoke", "System.Type::InvokeMember",
        "System.Reflection.EventInfo::AddEventHandler", "System.Reflection.EventInfo::RemoveEventHandler",
        "System.Activator::CreateInstance", "System.Delegate::CreateDelegate", "System.Reflection.Assembly::Load",
        "System.Reflection.Assembly::LoadFrom", "System.Reflection.Assembly::LoadFile",
        "System.Linq.Expressions.Expression::Assign", "System.Linq.Expressions.Expression::Call", "System.Linq.Expressions.Expression::Invoke",
        "System.Linq.Expressions.Expression::New", "System.Linq.Expressions.Expression::MakeMemberAccess",
        "System.Diagnostics.Process::Start", "System.Windows.Forms.Application::AddMessageFilter",
        "System.Windows.Forms.NativeWindow::AssignHandle",
    };
    private static readonly string[] ForbiddenNamespaces =
    {
        "System.Runtime.InteropServices.Marshal", "Microsoft.Win32", "System.Net", "System.Reflection.Emit", "System.Configuration",
    };
    // The only event subscriptions allowed: Click on our own menu items.
    private static readonly HashSet<string> AllowedEvents = new HashSet<string>
    {
        "System.Windows.Forms.ToolStripItem::add_Click", "System.Windows.Forms.ToolStripItem::remove_Click",
    };

    private static int _fail;

    private static int Main(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("usage: Audit <dll> <approved-strings.txt> [--write-strings]"); return 2; }
        using var fs = File.OpenRead(args[0]);
        using var pe = new PEReader(fs);
        var md = pe.GetMetadataReader();

        // 1. P/Invoke
        foreach (var h in md.MethodDefinitions)
        {
            var m = md.GetMethodDefinition(h);
            if ((m.Attributes & MethodAttributes.PinvokeImpl) != 0) Fail("P/Invoke method " + md.GetString(m.Name));
        }
        if (md.GetTableRowCount(TableIndex.ModuleRef) > 0 || md.GetTableRowCount(TableIndex.ImplMap) > 0) Fail("native module references or ImplMap rows present");

        // 2. type references
        int mpTypeRefs = 0;
        foreach (var h in md.TypeReferences)
        {
            var name = TypeRefName(md, h);
            var scope = Scope(md, h);
            if (scope == "MissionPlanner")
            {
                mpTypeRefs++;
                if (!MpTypes.Contains(name)) Fail("Mission Planner type outside allowlist: " + name);
            }
            foreach (var ns in ForbiddenNamespaces)
                if (name.StartsWith(ns + ".", StringComparison.Ordinal) || name == ns) Fail("forbidden API: " + name);
        }

        // 3. member references
        var events = new SortedSet<string>();
        foreach (var h in md.MemberReferences)
        {
            var mr = md.GetMemberReference(h);
            string parent = ParentName(md, mr.Parent, out string scope);
            string member = parent + "::" + md.GetString(mr.Name);
            if (scope == "MissionPlanner" && !MpMembers.Contains(member)) Fail("Mission Planner member outside allowlist: " + member);
            if (Forbidden.Contains(member)) Fail("forbidden call: " + member);
            string n = md.GetString(mr.Name);
            if (n.StartsWith("add_", StringComparison.Ordinal) || n.StartsWith("remove_", StringComparison.Ordinal))
            {
                events.Add(member);
                if (!AllowedEvents.Contains(member)) Fail("event subscription outside allowlist: " + member);
            }
            if (scope == "MissionPlanner" && n.StartsWith("set_", StringComparison.Ordinal) && member != "MissionPlanner.Plugin.Plugin::set_loopratehz")
                Fail("Mission Planner setter: " + member);
        }

        // 4. identifier-like string literals must be reviewed
        var strings = new SortedSet<string>(StringComparer.Ordinal);
        var h2 = MetadataTokens.UserStringHandle(1);
        while (!h2.IsNil)
        {
            var s = md.GetUserString(h2);
            if (Regex.IsMatch(s, @"^[A-Za-z_][A-Za-z0-9_.]*$")) strings.Add(s);
            h2 = md.GetNextHandle(h2);
        }
        if (args.Contains("--write-strings")) File.WriteAllLines(args[1], strings);
        var approved = new HashSet<string>(File.ReadAllLines(args[1]).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")), StringComparer.Ordinal);
        foreach (var s in strings) if (!approved.Contains(s)) Fail("unreviewed identifier-like string: \"" + s + "\"");
        foreach (var s in approved) if (!strings.Contains(s)) Console.WriteLine("  note: approved string no longer used: " + s);

        Console.WriteLine("  Mission Planner type refs: " + mpTypeRefs + ", event accessors: " + string.Join(", ", events));
        Console.WriteLine("  identifier-like strings reviewed: " + strings.Count);
        Console.WriteLine(_fail == 0 ? "AUDIT PASS" : "AUDIT FAIL (" + _fail + ")");
        return _fail == 0 ? 0 : 1;
    }

    private static void Fail(string msg) { _fail++; Console.WriteLine("  FAIL " + msg); }

    private static string TypeRefName(MetadataReader md, TypeReferenceHandle h)
    {
        var t = md.GetTypeReference(h);
        string ns = md.GetString(t.Namespace), n = md.GetString(t.Name);
        if (t.ResolutionScope.Kind == HandleKind.TypeReference) return TypeRefName(md, (TypeReferenceHandle)t.ResolutionScope) + "+" + n;
        return ns.Length > 0 ? ns + "." + n : n;
    }

    private static string Scope(MetadataReader md, TypeReferenceHandle h)
    {
        var t = md.GetTypeReference(h);
        switch (t.ResolutionScope.Kind)
        {
            case HandleKind.AssemblyReference: return md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)t.ResolutionScope).Name);
            case HandleKind.TypeReference: return Scope(md, (TypeReferenceHandle)t.ResolutionScope);
            default: return "";
        }
    }

    private static string ParentName(MetadataReader md, EntityHandle parent, out string scope)
    {
        scope = "";
        switch (parent.Kind)
        {
            case HandleKind.TypeReference: scope = Scope(md, (TypeReferenceHandle)parent); return TypeRefName(md, (TypeReferenceHandle)parent);
            case HandleKind.TypeDefinition: var td = md.GetTypeDefinition((TypeDefinitionHandle)parent); return md.GetString(td.Namespace) + "." + md.GetString(td.Name);
            case HandleKind.TypeSpecification:
                var blob = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)parent).Signature);
                var code = blob.ReadSignatureHeader();
                // generic instantiation: 0x15 GENERICINST, then CLASS/VALUETYPE, then type handle
                blob.Reset();
                if (blob.ReadByte() == 0x15) { blob.ReadByte(); var th = blob.ReadTypeHandle(); if (th.Kind == HandleKind.TypeReference) { scope = Scope(md, (TypeReferenceHandle)th); return TypeRefName(md, (TypeReferenceHandle)th); } }
                return "typespec";
            default: return parent.Kind.ToString();
        }
    }
}
