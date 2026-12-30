namespace PteFloatingSentence.Mac;

public sealed class MacSingleInstanceGuard : IDisposable
{
    private readonly FileStream _stream;
    private MacSingleInstanceGuard(FileStream stream) => _stream = stream;

    public static MacSingleInstanceGuard? TryAcquire(string? lockPath = null)
    {
        var path = lockPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "EnglishFloating", "instance.lock");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        try
        {
            var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return new MacSingleInstanceGuard(stream);
        }
        catch (IOException)
        {
            return null;
        }
    }

    public void Dispose() => _stream.Dispose();
}
