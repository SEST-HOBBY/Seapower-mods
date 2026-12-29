using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Sest.RuntimeFixes;

// What one method of Dynamic Campaign Mod does, as 16 hex digits that stay the
// same when the author rebuilds the mod without touching that method. The IL is
// read as text with every operand by name (not by token, which moves with every
// build), together with the lambdas, iterators and local functions the compiler
// split out of the method. Compiler numbers in names ("<Tick>b__79_5") are left
// out: an unrelated edit above the method renumbers them. The methods it calls
// are not followed; data/dcm-contracts.json names those that matter.
//
// The file is read with Cecil, so a method that names a game member this build
// does not have can still be read. Nothing is loaded or run.
internal static class DcmFingerprint
{
    // The fingerprint of "Namespace.Type::Method" (nested types with '/',
    // constructors ".ctor"): every overload with a body, in name order. Null
    // when the type or the method is not there.
    internal static string Of(ModuleDefinition module, string method)
    {
        int cut = method.IndexOf("::", StringComparison.Ordinal);
        var type = module.GetType(method.Substring(0, cut));
        string name = method.Substring(cut + 2);
        var found = type?.Methods.Where(m => m.Name == name && m.HasBody).OrderBy(m => m.FullName, StringComparer.Ordinal).ToList();
        if (found == null || found.Count == 0) return null;
        var text = new StringBuilder();
        var seen = new HashSet<MethodDefinition>();
        var queue = new Queue<MethodDefinition>();
        void Visit(MethodDefinition m) { if (m != null && m.HasBody && seen.Add(m)) queue.Enqueue(m); }
        foreach (var m in found) Visit(m);
        while (queue.Count > 0) Write(queue.Dequeue(), text, Visit);
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())), 0, 8).Replace("-", "").ToLowerInvariant();
    }

    private static readonly Regex Generated = new Regex(@"(?<=__|\||DisplayClass|AnonymousType)\d+(_\d+)*|(?<=<)\d+(?=>)", RegexOptions.CultureInvariant);

    private static string Name(string full) => full.IndexOf('<') < 0 ? full : Generated.Replace(full, "#");

    private static void Write(MethodDefinition m, StringBuilder text, Action<MethodDefinition> visit)
    {
        text.Append(Name(m.FullName)).Append(m.IsStatic ? " static\n" : "\n");
        var il = m.Body.Instructions;
        var at = new Dictionary<Instruction, int>();
        for (int i = 0; i < il.Count; i++) at[il[i]] = i;
        string To(Instruction i) => i == null ? "end" : at[i].ToString(CultureInfo.InvariantCulture);
        foreach (var v in m.Body.Variables) text.Append(".local ").Append(Name(v.VariableType.FullName)).Append('\n');
        foreach (var h in m.Body.ExceptionHandlers)
            text.Append(".try ").Append(h.HandlerType).Append(' ').Append(To(h.TryStart)).Append(' ').Append(To(h.TryEnd)).Append(' ').Append(To(h.HandlerStart)).Append(' ')
                .Append(To(h.HandlerEnd)).Append(' ').Append(h.CatchType == null ? "" : Name(h.CatchType.FullName)).Append('\n');
        foreach (var i in il)
        {
            // br.s and br are the same instruction; which one is written depends on the distance.
            string op = i.OpCode.Name;
            text.Append(op.EndsWith(".s", StringComparison.Ordinal) ? op.Substring(0, op.Length - 2) : op).Append(' ');
            switch (i.Operand)
            {
                case null: break;
                case Instruction target: text.Append(To(target)); break;
                case Instruction[] targets: text.Append(string.Join(",", targets.Select(To))); break;
                case string s: text.Append('"').Append(s).Append('"'); break;
                case VariableDefinition v: text.Append('V').Append(v.Index); break;
                case ParameterDefinition p: text.Append('A').Append(p.Index); break;
                case MemberReference r:
                    text.Append(Name(r.FullName));
                    Follow(r, m, visit);
                    break;
                case IFormattable n: text.Append(n.ToString(n is float || n is double ? "R" : null, CultureInfo.InvariantCulture)); break;
                default: text.Append(i.Operand); break;
            }
            text.Append('\n');
        }
    }

    // A lambda, local function or iterator the compiler split out of this
    // method: same outer type, and a generated name that carries the method's.
    private static void Follow(MemberReference r, MethodDefinition from, Action<MethodDefinition> visit)
    {
        if (!(r is MethodReference called) || r.DeclaringType is null || r.DeclaringType.Scope != from.Module) return;
        var target = called.DeclaringType is GenericInstanceType || called is GenericInstanceMethod ? called.GetElementMethod() : called;
        MethodDefinition d;
        try { d = target.Resolve(); }
        catch (AssemblyResolutionException) { return; }
        if (d == null || Outer(d.DeclaringType) != Outer(from.DeclaringType)) return;
        if (d.Name.StartsWith("<", StringComparison.Ordinal)) { visit(d); return; }
        // An iterator or async method's own class: its MoveNext holds the code.
        if (d.IsConstructor && d.DeclaringType.Name.StartsWith("<", StringComparison.Ordinal) && !d.DeclaringType.Name.StartsWith("<>", StringComparison.Ordinal))
            foreach (var step in d.DeclaringType.Methods.Where(x => x.Name == "MoveNext")) visit(step);
    }

    private static TypeDefinition Outer(TypeDefinition t)
    {
        while (t.DeclaringType != null) t = t.DeclaringType;
        return t;
    }
}
