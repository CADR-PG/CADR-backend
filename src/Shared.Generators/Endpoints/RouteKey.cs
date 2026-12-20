using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shared.Generators.Endpoints;

internal static class RouteKey
{
	// Only compare routes whose prefix and suffix can be resolved without executing user code.
	public static string? TryCreate(INamedTypeSymbol endpoint, string verb, Compilation compilation, CancellationToken token)
	{
		ExpressionSyntax? Property(string name)
		{
			var property = endpoint.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
			var syntax = property?.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(token) as PropertyDeclarationSyntax;
			return syntax?.ExpressionBody?.Expression ?? syntax?.Initializer?.Value;
		}

		string? Constant(ExpressionSyntax expression)
		{
			var model = compilation.GetSemanticModel(expression.SyntaxTree);
			if (model.GetConstantValue(expression, token) is { HasValue: true, Value: string text }) return text;
			return model.GetSymbolInfo(expression, token).Symbol is IFieldSymbol
				{ Name: "Empty", ContainingType.SpecialType: SpecialType.System_String } ? string.Empty : null;
		}

		if (Property("Route") is not { } route || Constant(route) is not { } suffix || Property("Group") is not { } group)
			return null;

		var symbol = compilation.GetSemanticModel(group.SyntaxTree).GetSymbolInfo(group, token).Symbol;
		if (symbol is IFieldSymbol { IsReadOnly: true } field &&
			field.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(token) is VariableDeclaratorSyntax { Initializer.Value: var initializer })
			group = initializer;

		if (group is not BaseObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: > 0 } creation ||
			creation.ArgumentList.Arguments[0] is not { NameColon: null } first || Constant(first.Expression) is not { } prefix)
			return null;

		var method = verb.Substring(1, verb.Length - "IEndpoint".Length).ToUpperInvariant();
		return $"{method} {prefix}/{suffix}".TrimEnd('/');
	}
}
