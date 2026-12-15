using System.Collections.Immutable;
using Boom.Remake.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Boom.Tests;

[TestClass]
public sealed class AnalyzerTests
{
    private const string MAGIC_NUMBER = "YTS0001";
    private const string RUNTIME_NAME = "System.Runtime";
    private static readonly MetadataReference RUNTIME = MetadataReference.CreateFromFile(System.Reflection.Assembly.Load(RUNTIME_NAME).Location);
    private static readonly MetadataReference CORE = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
    private static readonly MetadataReference LINQ = MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location);

    [TestMethod]
    [DataRow("int First(int[] a) => a[0];")]
    [DataRow("int Last(int[] a) => a[^1];")]
    [DataRow("bool Valid(int n) => n >= 0;")]
    [DataRow("bool Empty(int n) => n is <= 0;")]
    [DataRow("int Next(int index) => index + 1;")]
    [DataRow("int Previous(int index) => index - 1;")]
    [DataRow("int Spawn(int offset = 0) => offset;")]
    [DataRow("object Indices(int count) => System.Linq.Enumerable.Range(0, count);")]
    public async Task OrdinaryIndexAndBoundaryOperationsNeedNoAliases(string member)
    {
        var diagnostics = await _Analyze(member);
        Assert.IsFalse(diagnostics.Any(d => d.Id == MAGIC_NUMBER));
    }

    [TestMethod]
    [DataRow("int Choose(int[] a) => a[2];")]
    [DataRow("int Damage() => 1;")]
    [DataRow("int Speed(int n) => n * 20;")]
    [DataRow("bool Charged(int n) => n > 3;")]
    [DataRow("int Range(int start, int end) => end; int Test(int end) => Range(0, end);")]
    public async Task DomainValuesStillRequireNames(string member)
    {
        var diagnostics = await _Analyze(member);
        Assert.IsTrue(diagnostics.Any(d => d.Id == MAGIC_NUMBER));
    }

    private static async Task<ImmutableArray<Diagnostic>> _Analyze(string member)
    {
        const string NAME = "Fixture";
        const string PREFIX = "public class Fixture { public ", SUFFIX = " }", ANALYZER_ERROR = "AD0001";
        var source = PREFIX + member + SUFFIX;
        var tree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create(NAME, [tree], [CORE, LINQ, RUNTIME],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors.Select(d => d.ToString())));
        var diagnostics = await compilation.WithAnalyzers([new SourceStyleAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        Assert.IsFalse(diagnostics.Any(d => d.Id == ANALYZER_ERROR));
        return diagnostics;
    }
}
