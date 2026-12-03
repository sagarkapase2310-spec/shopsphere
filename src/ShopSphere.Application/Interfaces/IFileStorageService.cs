namespace ShopSphere.Application.Interfaces;

// Saves and deletes files (product images).
// Now: LocalFileStorageService saves to the wwwroot folder.
// Later: we can write an AzureBlobStorageService and change only one line in DI.
public interface IFileStorageService
{
    // Saves the file and returns its public URL, for example "/uploads/products/abc.jpg"
    Task<string> SaveFileAsync(Stream fileStream, string fileName, string folder);

    Task DeleteFileAsync(string fileUrl);
}
