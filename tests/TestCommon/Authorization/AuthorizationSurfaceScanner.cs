using System.Reflection;
using System.Reflection.Emit;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;

namespace TestCommon.Authorization;

/// <summary>
/// Finds, by reflection over compiled IL, every type that decides something about the caller's
/// authority -- and, separately, whether that type turns the decision into a refusal.
///
/// <para>
/// <b>Why IL and not a source grep.</b> The obvious implementation reads the .cs files and greps
/// for <c>HasPermission</c>. That is defeated by the ordinary shape of this codebase: the checks
/// sit inside <c>async Task&lt;Result&gt; Handle(...)</c> methods, so the call is emitted into a
/// compiler-generated state-machine type, and the check is often reached through a private helper
/// or a lambda. A grep also cannot tell a real call from the same word inside a doc comment -- and
/// this codebase's doc comments discuss <c>HasPermission</c> constantly, precisely because the
/// authorization semantics are subtle. Reading IL sees exactly the calls the runtime will make,
/// counts a helper or a lambda as part of the enclosing type, and cannot be fooled by prose.
/// </para>
///
/// <para>
/// <b>Scope is deliberately the type, not the method.</b> An <c>async</c> body, a local function,
/// a lambda and a private helper each compile to a different method (often on a different nested
/// type) than the one written in source, so method-level attribution would split a single guard
/// across several members and report most of them as unguarded. It would also miss the real shape
/// in <c>DownloadsController</c>, where the permission is consulted in one private helper and the
/// <c>Forbid()</c> is returned from two different actions. Rolling every nested and
/// compiler-generated member up into the declaring type is what makes the answer match what a
/// reviewer reading the file would say.
/// </para>
///
/// <para>
/// <b>Known limit, stated rather than hidden.</b> The scanner sees types that <i>do</i> consult the
/// caller's authority. It cannot see a type that <i>should</i> and does not -- no static analysis
/// can, because "should" is a product decision. What it does guarantee is that authority checks
/// cannot be added, moved or deleted unnoticed: a new one enters the surface and needs coverage,
/// and a deleted one leaves the surface, which breaks the inventory assertions that named it.
/// </para>
/// </summary>
public static class AuthorizationSurfaceScanner
{
    /// <summary>
    /// The <see cref="ICurrentUser"/> members that answer "what is this caller allowed to do".
    /// Property getters are named in their compiled form, which is what IL carries.
    ///
    /// <para>
    /// Note what is <b>not</b> here. <c>TenantId</c>, <c>ClaimTenantId</c>, <c>Id</c> and
    /// <c>IsAuthenticated</c> are read by almost every handler in the codebase for stamping rows
    /// and scoping queries; treating them as authorization decisions would make the surface
    /// "essentially every handler" and the gate meaningless. <c>IsSuperAdmin</c> and
    /// <c>IsSystemProtectedAdmin</c> <i>are</i> here: reading either one is always a claim about
    /// authority, whether it ends in a refusal or in a widened query scope.
    /// </para>
    /// </summary>
    private static readonly HashSet<string> CurrentUserDecisionMembers =
    [
        nameof(ICurrentUser.HasPermission),
        nameof(ICurrentUser.HasPermissionForTenant),
        nameof(ICurrentUser.HasRole),
        nameof(ICurrentUser.CanAccessTenant),
        $"get_{nameof(ICurrentUser.IsSuperAdmin)}",
        $"get_{nameof(ICurrentUser.IsSystemProtectedAdmin)}",
    ];

    /// <summary>
    /// <see cref="IPermissionChecker"/> is the second way a caller's authority is consulted -- a
    /// snapshot of the same permission set, taken at construction.
    ///
    /// <para>
    /// <c>GetCurrentTenantId</c> is excluded for the same reason <c>ICurrentUser.TenantId</c> is:
    /// reading which tenant the caller is in is not a decision about what the caller may do, and
    /// counting it pulled several Entitlements analytics handlers onto the surface on the strength
    /// of a query-scoping call alone.
    /// </para>
    /// </summary>
    private static readonly HashSet<string> PermissionCheckerDecisionMembers =
    [
        nameof(IPermissionChecker.HasPermission),
        nameof(IPermissionChecker.HasAnyPermission),
        nameof(IPermissionChecker.HasAllPermissions),
        nameof(IPermissionChecker.CanAccessTenant),
        nameof(IPermissionChecker.CanAccessTenantAsync),
    ];

    /// <summary>
    /// The two ways a refusal is produced in this codebase: the application-layer
    /// <c>Error.Forbidden</c> factory, which handlers return, and MVC's <c>ControllerBase.Forbid</c>,
    /// which controllers return. Matched on <c>ControllerBase</c> by name so this assembly needs no
    /// MVC reference of its own.
    /// </summary>
    private const string ControllerBaseTypeName = "Microsoft.AspNetCore.Mvc.ControllerBase";

    /// <summary>One type on the authorization surface.</summary>
    /// <param name="Type">The production type.</param>
    /// <param name="DecisionMembers">
    /// Which authority questions it asks, e.g. <c>HasPermission</c>, <c>get_IsSuperAdmin</c>.
    /// Sorted, for a stable failure message.
    /// </param>
    /// <param name="ProducesRefusal">
    /// Whether the same type also produces a refusal (<c>Error.Forbidden</c> or <c>Forbid()</c>).
    /// False means it consults the caller's authority only to shape what it returns -- a scope
    /// decision, not a gate -- and there is no refusal for a refusal test to assert.
    /// </param>
    public sealed record SurfaceEntry(
        Type Type,
        IReadOnlyList<string> DecisionMembers,
        bool ProducesRefusal
    )
    {
        /// <summary>Namespace-qualified name plus the members consulted, for failure output.</summary>
        public string Describe() => $"{Type.FullName} [{string.Join(", ", DecisionMembers)}]";
    }

    /// <summary>
    /// Scans <paramref name="assemblies"/> for types satisfying <paramref name="include"/> that
    /// consult the caller's authority.
    /// </summary>
    /// <param name="assemblies">Assemblies to scan. Load failures are skipped, not thrown.</param>
    /// <param name="include">
    /// Which types are candidates at all -- the caller decides whether the surface is request
    /// handlers, controllers, or both, and which infrastructure to exclude.
    /// </param>
    public static IReadOnlyList<SurfaceEntry> Scan(
        IEnumerable<Assembly> assemblies,
        Func<Type, bool> include
    )
    {
        var entries = new List<SurfaceEntry>();

        foreach (var assembly in assemblies)
        {
            foreach (var type in SafeGetTypes(assembly))
            {
                if (type.IsInterface || type.IsAbstract || !include(type))
                {
                    continue;
                }

                var decisions = new SortedSet<string>(StringComparer.Ordinal);
                var refuses = false;

                foreach (var called in CalledMethods(type))
                {
                    var declaring = called.DeclaringType;
                    if (declaring is null)
                    {
                        continue;
                    }

                    if (
                        (
                            declaring == typeof(ICurrentUser)
                            && CurrentUserDecisionMembers.Contains(called.Name)
                        )
                        || (
                            declaring == typeof(IPermissionChecker)
                            && PermissionCheckerDecisionMembers.Contains(called.Name)
                        )
                    )
                    {
                        decisions.Add(called.Name);
                    }

                    if (
                        (declaring == typeof(Error) && called.Name == nameof(Error.Forbidden))
                        || (declaring.FullName == ControllerBaseTypeName && called.Name == "Forbid")
                    )
                    {
                        refuses = true;
                    }
                }

                if (decisions.Count > 0)
                {
                    entries.Add(new SurfaceEntry(type, [.. decisions], refuses));
                }
            }
        }

        return [.. entries.OrderBy(e => e.Type.FullName, StringComparer.Ordinal)];
    }

    /// <summary>
    /// A partially-loadable assembly still yields the types that did load. Throwing here would
    /// make the gate's verdict depend on which optional dependency happened to be resolvable.
    /// </summary>
    private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
    }

    /// <summary>
    /// Every method the IL of <paramref name="type"/> calls, including from its nested and
    /// compiler-generated members (async state machines, lambda display classes, iterator blocks).
    /// </summary>
    private static IEnumerable<MethodBase> CalledMethods(Type type)
    {
        foreach (var method in DeclaredMethodsIncludingNested(type))
        {
            foreach (var called in ResolveCalls(method))
            {
                yield return called;
            }
        }
    }

    private static IEnumerable<MethodBase> DeclaredMethodsIncludingNested(Type type)
    {
        const BindingFlags Declared =
            BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.Instance
            | BindingFlags.Static
            | BindingFlags.DeclaredOnly;

        MethodBase[] own;
        Type[] nested;
        try
        {
            own =
            [
                .. type.GetMethods(Declared).Cast<MethodBase>(),
                .. type.GetConstructors(Declared),
            ];
            nested = type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
        }
        catch (TypeLoadException)
        {
            // A member whose signature references an unloadable type. The rest of the type is
            // still worth scanning, and a hard failure here would be a scan-order artifact.
            yield break;
        }

        foreach (var method in own)
        {
            yield return method;
        }

        foreach (var child in nested)
        {
            foreach (var method in DeclaredMethodsIncludingNested(child))
            {
                yield return method;
            }
        }
    }

    /// <summary>
    /// Resolves every <c>call</c>/<c>callvirt</c>/<c>newobj</c>/<c>ldftn</c> target in
    /// <paramref name="method"/>'s body. Anything unresolvable is skipped -- a missing resolution
    /// can only cause a member to be left off the surface, never wrongly added, and the inventory
    /// assertions in the gate would surface that as an entry that stopped matching.
    /// </summary>
    private static IEnumerable<MethodBase> ResolveCalls(MethodBase method)
    {
        byte[]? il;
        Type[]? typeArguments;
        Type[]? methodArguments;
        try
        {
            il = method.GetMethodBody()?.GetILAsByteArray();

            // ResolveMethod needs the enclosing generic context to resolve a token that mentions
            // T. Handlers are rarely generic, but the pipeline behaviors around them always are.
            typeArguments =
                method.DeclaringType?.IsGenericType == true
                    ? method.DeclaringType.GetGenericArguments()
                    : null;
            methodArguments = method is MethodInfo { IsGenericMethodDefinition: true } generic
                ? generic.GetGenericArguments()
                : null;
        }
        catch (Exception)
        {
            yield break;
        }

        if (il is null)
        {
            yield break;
        }

        var module = method.Module;
        foreach (var token in MethodTokens(il))
        {
            MethodBase? resolved;
            try
            {
                resolved = module.ResolveMethod(token, typeArguments, methodArguments);
            }
            catch (Exception)
            {
                continue;
            }

            if (resolved is not null)
            {
                yield return resolved;
            }
        }
    }

    /// <summary>
    /// Every <see cref="OpCode"/> keyed by its wire value, built from the framework's own table so
    /// this walker cannot drift from the real instruction set.
    /// </summary>
    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.FieldType == typeof(OpCode))
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(op => op.Value);

    /// <summary>
    /// Walks an IL stream instruction by instruction and returns the metadata tokens of every
    /// method-typed operand.
    ///
    /// <para>
    /// Full decoding rather than a scan for token-shaped bytes: <c>0x28</c> (<c>call</c>) occurs
    /// constantly inside other instructions' operands, so a pattern scan would resolve garbage
    /// tokens and report calls that do not exist. Walking every instruction's operand width keeps
    /// alignment exact. If an unknown opcode is met, alignment is no longer trustworthy and the
    /// walk stops -- returning what was read rather than guessing past it.
    /// </para>
    /// </summary>
    private static List<int> MethodTokens(byte[] il)
    {
        var tokens = new List<int>();
        var offset = 0;

        while (offset < il.Length)
        {
            short code = il[offset];
            if (code == 0xFE)
            {
                // The two-byte prefix. No single-byte opcode uses 0xFE, so this is unambiguous.
                if (offset + 1 >= il.Length)
                {
                    break;
                }

                code = (short)((0xFE << 8) | il[offset + 1]);
                offset += 2;
            }
            else
            {
                offset += 1;
            }

            if (!OpCodesByValue.TryGetValue(code, out var op))
            {
                break;
            }

            switch (op.OperandType)
            {
                case OperandType.InlineNone:
                    break;

                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    offset += 1;
                    break;

                case OperandType.InlineVar:
                    offset += 2;
                    break;

                case OperandType.InlineMethod:
                    if (offset + 4 <= il.Length)
                    {
                        tokens.Add(BitConverter.ToInt32(il, offset));
                    }

                    offset += 4;
                    break;

                case OperandType.InlineBrTarget:
                case OperandType.InlineField:
                case OperandType.InlineI:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.ShortInlineR:
                    offset += 4;
                    break;

                case OperandType.InlineI8:
                case OperandType.InlineR:
                    offset += 8;
                    break;

                case OperandType.InlineSwitch:
                    if (offset + 4 > il.Length)
                    {
                        return tokens;
                    }

                    offset += 4 + (BitConverter.ToInt32(il, offset) * 4);
                    break;

                default:
                    // An operand width this walker does not model. Alignment is lost; stop.
                    return tokens;
            }
        }

        return tokens;
    }
}
