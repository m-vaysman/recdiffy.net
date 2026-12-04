using System.Data;
using System.Globalization;

namespace RecDiffy;

public abstract class RecordSource
{
    internal abstract IReadOnlyList<RawRecord> Materialize(string sideName, string rowKey, CancellationToken cancellation);

    internal abstract Task<IReadOnlyList<RawRecord>> MaterializeAsync(string sideName, string rowKey, CancellationToken cancellation);

    // The columns the side declares, or null when it declares none. A source that knows its headers before it reads a row
    // refuses an input that lacks one; the others read as before.
    internal virtual IReadOnlyList<RawRecord> Materialize(string sideName, string rowKey, IReadOnlyList<string>? declaredColumns, CancellationToken cancellation) =>
        Materialize(sideName, rowKey, cancellation);

    internal virtual Task<IReadOnlyList<RawRecord>> MaterializeAsync(string sideName, string rowKey, IReadOnlyList<string>? declaredColumns, CancellationToken cancellation) =>
        MaterializeAsync(sideName, rowKey, cancellation);
}
