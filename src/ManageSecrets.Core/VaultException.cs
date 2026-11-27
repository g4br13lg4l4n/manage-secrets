namespace ManageSecrets.Core;

public enum VaultError
{
    InvalidCredentials,
    UserAlreadyExists,
    InvalidUsername,
    WeakMasterPassword,
    Corrupted,
    UnsupportedFormat,
    IoFailure,
}

public sealed class VaultException : Exception
{
    public VaultException(VaultError error, string message, Exception? inner = null) : base(message, inner)
    {
        Error = error;
    }

    public VaultError Error { get; }
}
