using System.Security.Cryptography;

namespace ManageSecrets.Core.Crypto;

/// <summary>
/// Contenedor de una clave simétrica en un arreglo "pinned" (el GC no lo copia ni lo mueve),
/// que se sobrescribe con ceros al liberarse.
/// </summary>
public sealed class SecretKey : IDisposable
{
    private readonly byte[] _buffer;
    private bool _disposed;

    private SecretKey(int size)
    {
        _buffer = GC.AllocateArray<byte>(size, pinned: true);
    }

    public static SecretKey Generate(int size = KeyDerivation.KeySize)
    {
        var key = new SecretKey(size);
        RandomNumberGenerator.Fill(key._buffer);
        return key;
    }

    /// <summary>Copia el material de clave y borra el arreglo de origen.</summary>
    public static SecretKey TakeOwnership(byte[] source)
    {
        var key = new SecretKey(source.Length);
        source.CopyTo(key._buffer, 0);
        CryptographicOperations.ZeroMemory(source);
        return key;
    }

    public ReadOnlySpan<byte> Span
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _buffer;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        CryptographicOperations.ZeroMemory(_buffer);
        _disposed = true;
    }
}
