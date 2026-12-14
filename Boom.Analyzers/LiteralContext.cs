using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Boom.Remake.Analyzers;

internal static class LiteralContext
{
    public static bool AllowsLiteral(SyntaxNode node) =>
        node.FirstAncestorOrSelf<AttributeSyntax>() is not null ||
        node.Ancestors().OfType<EqualsValueClauseSyntax>().Any(clause => clause.Parent switch
        {
            EnumMemberDeclarationSyntax => true,
            VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax field } =>
                IsConstantField(field),
            VariableDeclaratorSyntax { Parent.Parent: LocalDeclarationStatementSyntax local } =>
                local.Modifiers.Any(SyntaxKind.ConstKeyword),
            _ => false
        });

    public static bool IsConstantField(FieldDeclarationSyntax field) =>
        field.Modifiers.Any(SyntaxKind.ConstKeyword) ||
        field.Modifiers.Any(SyntaxKind.StaticKeyword) && field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword);
}
