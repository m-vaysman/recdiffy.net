namespace RecDiffy;

// Why a cell holds no value. NotEmpty is also what a null written without a reason carries until RowContext.Write classifies it.
public enum EmptyReason : byte
{
    NotEmpty = 0,
    BlankInSource,
    NeverWritten,
    ErasedByRule,
    Unreadable,
    MembersDisagree,
    IncompleteSum,
    Overflow,
    ColumnAbsent,
    /// <summary>Profile format version 2: a rule's <c>when</c> condition was unknown for the row, because its subject is blank or unknown, so the rule did not run and the field it writes is unknown.</summary>
    ConditionUnknown,
}
