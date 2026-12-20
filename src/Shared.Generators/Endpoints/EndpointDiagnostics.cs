using Microsoft.CodeAnalysis;

namespace Shared.Generators.Endpoints;

internal static class EndpointDiagnostics
{
	public static readonly DiagnosticDescriptor MissingHandler = Rule("CADR001", "'{0}' must declare exactly one Handle method");
	private static readonly DiagnosticDescriptor InvalidHandler = Rule("CADR002", "'{0}.Handle' must be public, static and non-generic");
	private static readonly DiagnosticDescriptor InvalidRequest = Rule("CADR003", "'{0}.Handle' must take a readonly record struct as its first parameter");
	private static readonly DiagnosticDescriptor MissingBinding = Rule("CADR004", "Annotate the request of '{0}.Handle' with [AsParameters]");
	private static readonly DiagnosticDescriptor InvalidResult = Rule("CADR005", "'{0}.Handle' must return Task<IResult>");
	private static readonly DiagnosticDescriptor InvalidParameters = Rule("CADR006", "'{0}.Handle' must take exactly two parameters: a request and a CancellationToken");
	public static readonly DiagnosticDescriptor InvalidVerb = Rule("CADR007", "'{0}' must implement exactly one HTTP verb interface instead of IEndpointV2 directly");
	public static readonly DiagnosticDescriptor DuplicateRoute = Rule("CADR008", "Route '{0}' is already registered by '{1}'");

	private static DiagnosticDescriptor Rule(string id, string message) =>
		new(id, "Invalid endpoint declaration", message, "Endpoints", DiagnosticSeverity.Error, isEnabledByDefault: true);

	public static Diagnostic? Validate(IMethodSymbol handle, Compilation compilation)
	{
		Diagnostic Error(DiagnosticDescriptor rule) => Diagnostic.Create(rule, handle.Locations[0], handle.ContainingType.Name);

		if (!handle.IsStatic || handle.DeclaredAccessibility != Accessibility.Public || handle.IsGenericMethod)
			return Error(InvalidHandler);

		if (handle.Parameters.Length != 2 || handle.Parameters.Any(parameter => parameter.RefKind != RefKind.None) ||
			!SymbolEqualityComparer.Default.Equals(handle.Parameters[1].Type, compilation.GetTypeByMetadataName("System.Threading.CancellationToken")))
			return Error(InvalidParameters);

		var request = handle.Parameters[0];
		if (request.Type is not INamedTypeSymbol { TypeKind: TypeKind.Struct, IsRecord: true, IsReadOnly: true })
			return Error(InvalidRequest);

		var binding = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Http.AsParametersAttribute");
		if (!request.GetAttributes().Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, binding)))
			return Error(MissingBinding);

		if (handle.ReturnType is not INamedTypeSymbol { Arity: 1 } task ||
			!SymbolEqualityComparer.Default.Equals(task.OriginalDefinition, compilation.GetTypeByMetadataName("System.Threading.Tasks.Task`1")) ||
			!SymbolEqualityComparer.Default.Equals(task.TypeArguments[0], compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Http.IResult")))
			return Error(InvalidResult);

		return null;
	}
}
