using RecDiffy;

public sealed record Settlement(string ProcessorRef, string Auth, string Last4, decimal Gross, decimal Fee, DateOnly SettledOn);
