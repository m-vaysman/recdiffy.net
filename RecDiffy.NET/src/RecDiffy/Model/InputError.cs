namespace RecDiffy;

/// <summary>One reason an input cannot be run against a profile. Unlike a <see cref="ProfileError"/>, the profile is sound: the input is not.</summary>
public sealed record InputError(string Code, string Message);
