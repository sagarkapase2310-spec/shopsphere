using Microsoft.AspNetCore.Hosting;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.Infrastructure.Services;

// Saves files inside the API's "wwwroot" folder.
// Files in wwwroot can be opened in the browser, for example:
// http://localhost:5031/uploads/products/abc.jpg
public class LocalFileStorageService : IFileStorageService
{
    private readonly string _webRootPath;

    public LocalFileStorageService(IWebHostEnvironment environment)
    {
        _webRootPath = Path.Combine(environment.ContentRootPath, "wwwroot");
    }

    public async Task<string> SaveFileAsync(Stream fileStream, string fileName, string folder)
    {
        string folderPath = Path.Combine(_webRootPath, "uploads", folder);
        Directory.CreateDirectory(folderPath); // does nothing if it already exists

        // Use a new random name, so two files never have the same name
        // and nobody can upload a file with a dangerous name.
        string extension = Path.GetExtension(fileName).ToLowerInvariant();
        string newFileName = $"{Guid.NewGuid()}{extension}";
        string fullPath = Path.Combine(folderPath, newFileName);

        using (var outputStream = new FileStream(fullPath, FileMode.Create))
        {
            await fileStream.CopyToAsync(outputStream);
        }

        return $"/uploads/{folder}/{newFileName}";
    }

    public Task DeleteFileAsync(string fileUrl)
    {
        // "/uploads/products/abc.jpg" -> "<wwwroot>\uploads\products\abc.jpg"
        string relativePath = fileUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        string fullPath = Path.GetFullPath(Path.Combine(_webRootPath, relativePath));

        // Safety check: only delete files inside wwwroot.
        if (fullPath.StartsWith(_webRootPath, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}
