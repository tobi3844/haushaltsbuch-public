namespace Haushalt.App.Services;

/// <summary>File exchange with the outside of the app. Network is only ever done by the target app.</summary>
public interface IFileService
{
    /// <summary>Directory for temporary hand-over files.</summary>
    string CacheDirectory { get; }

    /// <summary>Lets the user pick a file and copies it into the cache directory; null when cancelled.</summary>
    Task<string?> PickToCacheAsync(string title);

    Task ShareAsync(string path, string title, string contentType);
}

public sealed class FileService : IFileService
{
    public string CacheDirectory => FileSystem.CacheDirectory;

    public async Task<string?> PickToCacheAsync(string title)
    {
        var picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = title });
        if (picked is null)
            return null;

        // Restore needs a real path (core-api section 5); the picker only guarantees a stream.
        var target = Path.Combine(CacheDirectory, "restore-" + Guid.NewGuid().ToString("N") + ".db");
        await using (var source = await picked.OpenReadAsync())
        await using (var file = File.Create(target))
            await source.CopyToAsync(file);
        return target;
    }

    public Task ShareAsync(string path, string title, string contentType) =>
        Share.Default.RequestAsync(new ShareFileRequest(title, new ShareFile(path, contentType)));
}
