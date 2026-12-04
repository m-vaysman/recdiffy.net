namespace RecDiffy.Excel;

/// <summary>A report role: the meaning a report gives to a canonical field. <see cref="FieldMap"/> binds roles to field names.</summary>
public enum ReportRole
{
    Counterparty,
    Instrument,
    Asset,
    Side,
    TradeDate,
    SettleDate,
    Quantity,
    Price,
    Currency,
    NetCash,
    Accrued,
    Fees,

    /// <summary>Optional: the book an allocation is booked to (BO5).</summary>
    Book,

    /// <summary>Optional: the lifecycle action field the profile's lifecycle consolidation reads (BO4).</summary>
    LifecycleAction,

    /// <summary>Optional: the lifecycle target field the profile's lifecycle consolidation reads (BO4).</summary>
    LifecycleTarget,
}
