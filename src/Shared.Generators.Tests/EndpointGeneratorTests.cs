using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shared.Generators.Endpoints;
using Xunit;

namespace Shared.Generators.Tests;

public sealed class EndpointGeneratorTests
{
	private const string Source = """
		using System.Threading;
		using System.Threading.Tasks;
		using Microsoft.AspNetCore.Builder;
		using Microsoft.AspNetCore.Http;
		using Shared.Endpoints;

		namespace Example;

		internal readonly record struct Query(int Page);
		internal static class Groups
		{
			public static readonly EndpointGroup Items = new("items", "Items");
		}

		internal sealed class ListItems : IGetEndpoint
		{
			public static EndpointGroup Group => Groups.Items;
			public static string Route => string.Empty;
			public static void Configure(RouteHandlerBuilder endpoint) { }
			public static Task<IResult> Handle([AsParameters] Query query, CancellationToken token) => throw null!;
		}
		""";

	private const string SecondEndpoint = """

		internal sealed class CreateItem : IPostEndpoint
		{
			public static EndpointGroup Group => new("items", "Another tag");
			public static string Route => "";
			public static void Configure(RouteHandlerBuilder endpoint) { }
			public static Task<IResult> Handle([AsParameters] Query query, CancellationToken token) => throw null!;
		}
		""";

	private static readonly CSharpCompilation BaseCompilation = CSharpCompilation.Create("Example",
		references: ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
			.Select(path => MetadataReference.CreateFromFile(path)),
		options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

	private static GeneratorDriver Run(string source, out Compilation result)
	{
		var input = BaseCompilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(source));
		return CSharpGeneratorDriver.Create(new EndpointGenerator()).RunGeneratorsAndUpdateCompilation(input, out result, out _);
	}

	[Fact]
	public void GeneratesCompilableRegistrationsForDifferentVerbsOnTheSameRoute()
	{
		var run = Run(Source + SecondEndpoint, out var output).GetRunResult();
		Assert.Empty(run.Diagnostics);
		Assert.Empty(output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
		var code = Assert.Single(run.GeneratedTrees).ToString();
		Assert.Contains("MapEndpoint<global::Example.ListItems, global::Example.Query>(global::Example.ListItems.Handle)", code, StringComparison.Ordinal);
		Assert.Contains("MapEndpoint<global::Example.CreateItem, global::Example.Query>(global::Example.CreateItem.Handle)", code, StringComparison.Ordinal);
	}

	[Fact]
	public void RemovingAnEndpointDropsItsRegistrationOnTheNextRun()
	{
		var driver = Run(Source + SecondEndpoint, out _);
		var input = BaseCompilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(Source));
		var run = driver.RunGenerators(input).GetRunResult();
		Assert.Empty(run.Diagnostics);
		var code = Assert.Single(run.GeneratedTrees).ToString();
		Assert.Contains("ListItems.Handle", code, StringComparison.Ordinal);
		Assert.DoesNotContain("CreateItem.Handle", code, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("Handle(", "Execute(", "CADR001")]
	[InlineData("public static Task", "private static Task", "CADR002")]
	[InlineData("readonly record struct", "record struct", "CADR003")]
	[InlineData("readonly record struct Query(int Page);", "readonly struct Query { }", "CADR003")]
	[InlineData("[AsParameters]", "", "CADR004")]
	[InlineData("Task<IResult>", "Task<int>", "CADR005")]
	[InlineData(", CancellationToken token", "", "CADR006")]
	[InlineData("IGetEndpoint", "IEndpointV2", "CADR007")]
	public void InvalidEndpointsFailAtTheDeclaration(string original, string replacement, string id)
	{
		var run = Run(Source.Replace(original, replacement, StringComparison.Ordinal), out _).GetRunResult();
		var error = Assert.Single(run.Diagnostics);
		Assert.Equal(id, error.Id);
		Assert.Equal(DiagnosticSeverity.Error, error.Severity);
		Assert.True(error.Location.IsInSource);
		Assert.DoesNotContain("ListItems.Handle", Assert.Single(run.GeneratedTrees).ToString(), StringComparison.Ordinal);
	}

	[Fact]
	public void RejectsDuplicateRoutesEvenWhenTheGroupIsDeclaredInDifferentWays()
	{
		var source = Source + SecondEndpoint.Replace("IPostEndpoint", "IGetEndpoint", StringComparison.Ordinal);
		var run = Run(source, out _).GetRunResult();
		var error = Assert.Single(run.Diagnostics);
		Assert.Equal("CADR008", error.Id);
		Assert.Contains("GET items", error.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
	}
}
