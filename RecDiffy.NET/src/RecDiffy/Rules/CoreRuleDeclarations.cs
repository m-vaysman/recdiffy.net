using System.Collections.Immutable;

namespace RecDiffy;

internal static class CoreRuleDeclarations
{
    // The arguments each core rule reads, as its registration in RuleRegistry.CreateCore and its class read them.
    // Every core rule reads its from out of the row's source cells and nowhere else, so from names a source column.
    public static RuleRegistry DeclareCoreRules(this RuleRegistry registry) => registry
        .Declare("decimal.parse", RuleDeclaration.Scalars("from", "to").Column("from").WritingNumber(NumberOrigin.Source))
        .Declare("decimal.scale", RuleDeclaration.Scalars("from", "to", "factor").Column("from").WritingNumber(NumberOrigin.Source))
        .Declare("date.parse", RuleDeclaration.Of(["from", "to", "formatBy"], ["formats"], []).Column("from").Field("formatBy").AsText("formatBy").Writing(FieldType.Date))
        .Declare("symbol.map", RuleDeclaration.Of(["from", "to", "passthrough"], [], ["map"]).Column("from").Writing(FieldType.Symbol))
        .Declare("identifier.map", RuleDeclaration.Scalars("from", "to", "scheme", "scope").Column("from").Writing(FieldType.Identifier))
        .Declare("text.copy", RuleDeclaration.Scalars("from", "to").Column("from").Writing(FieldType.Text))
        .Declare("text.regex", RuleDeclaration.Scalars("from", "to", "pattern", "replacement", "ignoreCase", "passthrough", "case").Column("from").Writing(FieldType.Symbol, FieldType.Text))
        .Declare("required.present", RuleDeclaration.Of([], ["fields"], []).Field("fields"));
}
