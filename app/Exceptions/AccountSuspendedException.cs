namespace StarterKit.Exceptions;

/// <summary>Example domain exception; throwing it does not itself suspend an account.</summary>
public sealed class AccountSuspendedException(string reason = "Account access was suspended.") : Exception(reason);
