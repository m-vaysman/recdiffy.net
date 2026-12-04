using RecDiffy.Results;

namespace RecDiffy.IO.Tests.OracleMatrix;

// A field difference the oracle states, in its own field vocabulary. Delta is right minus left, as the oracle writes it.
internal sealed record OracleDelta(string Field, decimal Delta);
