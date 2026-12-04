namespace RecDiffy.Results;

/// <summary>Where a side's culture came from: its own declaration, the run's declaration, or the server's culture when neither was declared.</summary>
public enum CultureOrigin
{
    Side,
    Run,
    Server,
}
