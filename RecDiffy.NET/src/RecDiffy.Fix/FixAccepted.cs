namespace RecDiffy.Fix;

public sealed record FixAccepted(FixMessage Message) : FixReading(Message.Text);
