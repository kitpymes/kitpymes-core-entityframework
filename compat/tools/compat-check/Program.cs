// Comprueba que cada ensamblado Kitpymes.* de una carpeta sólo usa tipos y miembros de otros
// Kitpymes.* que existen en las versiones de esa misma carpeta. Lo que falte es un
// MissingMethodException, MissingFieldException o TypeLoadException al ejecutar.
// Uso: compat-check <carpeta> [prefijo]. Sale con 1 si falta algo, con 2 si no hay nada que comprobar.
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

var dir = args.Length > 0 ? args[0] : throw new ArgumentException("Falta la carpeta.");
var prefix = args.Length > 1 ? args[1] : "Kitpymes.";

var asms = new Dictionary<string, Asm>(StringComparer.OrdinalIgnoreCase);
foreach (var file in Directory.GetFiles(dir, prefix + "*.dll"))
{
    var a = Asm.Load(file);
    if (a is not null) asms[a.Name] = a;
}
if (asms.Count < 2) { Console.Error.WriteLine($"Sólo {asms.Count} ensamblados {prefix}* en {dir}: no hay nada que comprobar."); return 2; }

int fallos = 0, refs = 0;
var noComprobables = new SortedSet<string>(StringComparer.Ordinal);
foreach (var a in asms.Values.OrderBy(x => x.Name))
{
    var r = a.Reader;
    var vistos = new HashSet<string>();
    foreach (var h in r.TypeReferences)
    {
        var (asmName, full) = a.TypeRefTarget(h);
        if (asmName is null || !asmName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
        refs++;
        if (!asms.TryGetValue(asmName, out var t)) { Report($"{a.Name}: falta el ensamblado {asmName} (tipo {full})"); continue; }
        if (!t.Types.ContainsKey(full)) Report($"{a.Name}: falta el tipo {full} en {t.Name} {t.Version}");
    }
    foreach (var h in r.MemberReferences)
    {
        var m = r.GetMemberReference(h);
        var (asmName, full) = a.ParentTarget(m.Parent);
        if (asmName is null || !asmName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
        refs++;
        if (!asms.TryGetValue(asmName, out var t) || !t.Types.ContainsKey(full)) continue; // ya avisado como tipo
        var name = r.GetString(m.Name);
        var kind = m.GetKind();
        var sig = kind == MemberReferenceKind.Method
            ? Sig.Method(m.DecodeMethodSignature(Sig.Provider, null))
            : m.DecodeFieldSignature(Sig.Provider, null);
        if (!Find(t, full, name, kind, sig, 0))
        {
            var texto = $"{a.Name}: falta {(kind == MemberReferenceKind.Method ? "el método" : "el campo")} {full}.{name} {sig} en {t.Name} {t.Version}";
            if (vistos.Add(texto)) Report(texto);
        }
    }
}
Console.WriteLine($"{asms.Count} ensamblados, {refs} referencias entre ellos, {fallos} que no existen.");
foreach (var n in noComprobables) Console.WriteLine("::warning::No comprobable (heredado de fuera de " + prefix + "): " + n);
foreach (var a in asms.Values.OrderBy(x => x.Name)) Console.WriteLine($"  {a.Name} {a.Version}");
if (refs == 0) { Console.Error.WriteLine("Ninguna referencia entre ensamblados: no se ha comprobado nada."); return 2; }
return fallos == 0 ? 0 : 1;

void Report(string s) { fallos++; Console.WriteLine("::error::" + s); }

bool Find(Asm t, string type, string name, MemberReferenceKind kind, string sig, int depth)
{
    if (depth > 20 || !t.Types.TryGetValue(type, out var td)) return false;
    var key = (kind == MemberReferenceKind.Method ? "M:" : "F:") + name + " " + sig;
    if (td.Members.Contains(key)) return true;
    // Un miembro heredado: se sigue la base si es de los ensamblados comprobados.
    if (td.BaseAsm is null || td.BaseType is null) return false;
    if (asms.TryGetValue(td.BaseAsm, out var b))
        return Find(b, td.BaseType, name, kind, sig, depth + 1);
    // La base no es de Kitpymes. Si es object, ValueType o Enum, sólo pueden venir de ella sus miembros conocidos;
    // cualquier otro no existe. Si es otra (DbContext, Exception…), no se puede comprobar aquí: se avisa.
    if (td.BaseType is "System.Object" or "System.ValueType" or "System.Enum")
        return name is "ToString" or "Equals" or "GetHashCode" or "GetType" or "MemberwiseClone" or "Finalize" or "ReferenceEquals" or "CompareTo" or "HasFlag";
    noComprobables.Add($"{type}.{name} {sig} (base {td.BaseType})");
    return true;
}

sealed class TypeInfo
{
    public HashSet<string> Members { get; } = [];
    public string? BaseAsm { get; set; }
    public string? BaseType { get; set; }
}

sealed class Asm
{
    public required string Name { get; init; }
    public required Version Version { get; init; }
    public required MetadataReader Reader { get; init; }
    public Dictionary<string, TypeInfo> Types { get; } = new(StringComparer.Ordinal);

    public static Asm? Load(string file)
    {
        var pe = new PEReader(File.OpenRead(file));
        if (!pe.HasMetadata) return null;
        var r = pe.GetMetadataReader();
        if (!r.IsAssembly) return null;
        var def = r.GetAssemblyDefinition();
        var a = new Asm { Name = r.GetString(def.Name), Version = def.Version, Reader = r };
        foreach (var h in r.TypeDefinitions)
        {
            var td = r.GetTypeDefinition(h);
            var info = new TypeInfo();
            if (!td.BaseType.IsNil) { var (ba, bt) = a.AnyTarget(td.BaseType); info.BaseAsm = ba; info.BaseType = bt; }
            foreach (var mh in td.GetMethods())
            {
                var md = r.GetMethodDefinition(mh);
                info.Members.Add("M:" + r.GetString(md.Name) + " " + Sig.Method(md.DecodeSignature(Sig.Provider, null)));
            }
            foreach (var fh in td.GetFields())
            {
                var fd = r.GetFieldDefinition(fh);
                info.Members.Add("F:" + r.GetString(fd.Name) + " " + fd.DecodeSignature(Sig.Provider, null));
            }
            a.Types[Sig.DefName(r, h)] = info;
        }
        // Tipos reenviados a otro ensamblado: existen para el cargador.
        foreach (var eh in r.ExportedTypes)
        {
            var et = r.GetExportedType(eh);
            var ns = r.GetString(et.Namespace);
            var n = (ns.Length > 0 ? ns + "." : "") + r.GetString(et.Name);
            a.Types.TryAdd(n, new TypeInfo { BaseAsm = "?", BaseType = null });
        }
        return a;
    }

    public (string? asm, string full) TypeRefTarget(TypeReferenceHandle h)
    {
        var tr = Reader.GetTypeReference(h);
        var name = Reader.GetString(tr.Name);
        var ns = Reader.GetString(tr.Namespace);
        var scope = tr.ResolutionScope;
        if (scope.Kind == HandleKind.TypeReference)
        {
            var (asm, outer) = TypeRefTarget((TypeReferenceHandle)scope);
            return (asm, outer + "+" + name);
        }
        var full = (ns.Length > 0 ? ns + "." : "") + name;
        if (scope.Kind == HandleKind.AssemblyReference)
            return (Reader.GetString(Reader.GetAssemblyReference((AssemblyReferenceHandle)scope).Name), full);
        return (null, full);
    }

    public (string? asm, string full) AnyTarget(EntityHandle h) => h.Kind switch
    {
        HandleKind.TypeReference => TypeRefTarget((TypeReferenceHandle)h),
        HandleKind.TypeDefinition => (Name, Sig.DefName(Reader, (TypeDefinitionHandle)h)),
        HandleKind.TypeSpecification => SpecTarget((TypeSpecificationHandle)h),
        _ => (null, ""),
    };

    public (string? asm, string full) ParentTarget(EntityHandle parent) => parent.Kind switch
    {
        HandleKind.TypeReference or HandleKind.TypeSpecification => AnyTarget(parent),
        _ => (null, ""),
    };

    (string? asm, string full) SpecTarget(TypeSpecificationHandle h)
    {
        // Instancia de un genérico (Result<T>…): el miembro está en la definición genérica.
        var blob = Reader.GetBlobReader(Reader.GetTypeSpecification(h).Signature);
        var code = blob.ReadSignatureTypeCode();
        if (code != SignatureTypeCode.GenericTypeInstance) return (null, "");
        blob.ReadSignatureTypeCode();
        var gh = blob.ReadTypeHandle();
        return AnyTarget(gh);
    }
}

static class Sig
{
    public static readonly TypeNames Provider = new();

    public static string Method(MethodSignature<string> s) =>
        $"{s.ReturnType}({string.Join(",", s.ParameterTypes)}){(s.GenericParameterCount > 0 ? "`" + s.GenericParameterCount : "")}";

    public static string DefName(MetadataReader r, TypeDefinitionHandle h)
    {
        var td = r.GetTypeDefinition(h);
        var name = r.GetString(td.Name);
        if (td.IsNested) return DefName(r, td.GetDeclaringType()) + "+" + name;
        var ns = r.GetString(td.Namespace);
        return (ns.Length > 0 ? ns + "." : "") + name;
    }

    public sealed class TypeNames : ISignatureTypeProvider<string, object?>
    {
        public string GetArrayType(string e, ArrayShape s) => e + "[" + new string(',', s.Rank - 1) + "]";
        public string GetByReferenceType(string e) => e + "&";
        public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr(" + Method(s) + ")";
        public string GetGenericInstantiation(string g, ImmutableArray<string> a) => g + "<" + string.Join(",", a) + ">";
        public string GetGenericMethodParameter(object? c, int i) => "!!" + i;
        public string GetGenericTypeParameter(object? c, int i) => "!" + i;
        public string GetModifiedType(string m, string u, bool req) => u;
        public string GetPinnedType(string e) => e;
        public string GetPointerType(string e) => e + "*";
        public string GetPrimitiveType(PrimitiveTypeCode c) => "System." + c;
        public string GetSZArrayType(string e) => e + "[]";
        public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) => DefName(r, h);
        public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k)
        {
            var tr = r.GetTypeReference(h);
            var name = r.GetString(tr.Name);
            if (tr.ResolutionScope.Kind == HandleKind.TypeReference)
                return GetTypeFromReference(r, (TypeReferenceHandle)tr.ResolutionScope, k) + "+" + name;
            var ns = r.GetString(tr.Namespace);
            return (ns.Length > 0 ? ns + "." : "") + name;
        }
        public string GetTypeFromSpecification(MetadataReader r, object? c, TypeSpecificationHandle h, byte k) =>
            r.GetTypeSpecification(h).DecodeSignature(this, c);
    }
}
